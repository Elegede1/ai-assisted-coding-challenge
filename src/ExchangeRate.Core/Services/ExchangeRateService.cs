using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ExchangeRate.Core.Entities;
using ExchangeRate.Core.Enums;
using ExchangeRate.Core.Interfaces;
using ExchangeRate.Core.Interfaces.Providers;
using FluentResults;
using Microsoft.Extensions.Logging;

namespace ExchangeRate.Core.Services
{
    public class ExchangeRateService : IExchangeRateService
    {
        private readonly IRateCache _rateCache;
        private readonly IExchangeRateRepository _repository;
        private readonly IRateCalculator _calculator;
        private readonly IExchangeRateProviderFactory _providerFactory;
        private readonly ILogger<ExchangeRateService> _logger;

        // Concurrency Control
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

        public ExchangeRateService(
            IRateCache rateCache,
            IExchangeRateRepository repository,
            IRateCalculator calculator,
            IExchangeRateProviderFactory providerFactory,
            ILogger<ExchangeRateService> logger)
        {
            _rateCache = rateCache;
            _repository = repository;
            _calculator = calculator;
            _providerFactory = providerFactory;
            _logger = logger;
        }

        public Result<decimal> GetRate(
            string fromCurrencyCode,
            string toCurrencyCode,
            DateTime date,
            ExchangeRateSources? source = null,
            ExchangeRateFrequencies? frequency = null)
        {
             if (!Enum.TryParse<CurrencyTypes>(fromCurrencyCode, true, out var fromCurrency))
                return Result.Fail($"Invalid from currency code: {fromCurrencyCode}");
            
            if (!Enum.TryParse<CurrencyTypes>(toCurrencyCode, true, out var toCurrency))
                return Result.Fail($"Invalid to currency code: {toCurrencyCode}");

            return GetRate(fromCurrency, toCurrency, date, source, frequency);
        }

        public Result<decimal> GetRate(
            CurrencyTypes fromCurrency, 
            CurrencyTypes toCurrency, 
            DateTime date, 
            ExchangeRateSources? source = null, 
            ExchangeRateFrequencies? frequency = null)
        {
            // Default to ECB/Daily if not specified (User Requirement 8: Automatic resolution)
            // Ideally this would be smarter, but for now we default to legacy behavior defaults.
            var selectedSource = source ?? ExchangeRateSources.ECB;
            var selectedFrequency = frequency ?? ExchangeRateFrequencies.Daily;
            
            // Normalize Date
            date = date.Date;

            try 
            {
                // Execute async logic synchronously to match interface constraints.
                return GetRateAsync(fromCurrency, toCurrency, date, selectedSource, selectedFrequency).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in GetRate");
                return Result.Fail(new Error("Unexpected error").CausedBy(ex));
            }
        }

        private async Task<Result<decimal>> GetRateAsync(
            CurrencyTypes fromCurrency,
            CurrencyTypes toCurrency,
            DateTime date,
            ExchangeRateSources source,
            ExchangeRateFrequencies frequency)
        {
            if (fromCurrency == toCurrency)
                return Result.Ok(1m);

            // 1. Try to Calculate (handles Pegged, Direct Cache Hit, Cross-Currency)
            var provider = _providerFactory.GetExchangeRateProvider(source);
            var providerBaseCurrency = provider.Currency; 
            var quoteType = provider.QuoteType;

            return await _calculator.CalculateRateAsync(
                fromCurrency, 
                toCurrency, 
                date, 
                source, 
                frequency, 
                providerBaseCurrency,
                quoteType,
                async (c, d) => await GetBaseRate(c, d, source, frequency));
        }

        private async Task<decimal?> GetBaseRate(
            CurrencyTypes currency, 
            DateTime date, 
            ExchangeRateSources source, 
            ExchangeRateFrequencies frequency)
        {
            // 1. Check Cache
            var cachedRate = _rateCache.GetRate(currency, date, source, frequency);
            if (cachedRate.HasValue) return cachedRate.Value;

            if (_rateCache.IsRateMissing(currency, date, source, frequency)) return null;

            // 2. Lookup Core (DB + Provider Fetch + Fallback)
            var rawRate = await GetRawBaseRate(currency, date, source, frequency);

            if (rawRate.HasValue)
            {
                // We no longer invert here because RateCalculator now handles QuoteType natively.
                // This prevents precision loss from double inversion (1/(1/x)).
                _rateCache.SetRate(currency, date, source, frequency, rawRate.Value);
                return rawRate.Value;
            }

            // 3. Handle Pegged Currencies (Derive from their anchor)
            var peg = Entities.PeggedCurrency.InitialData.FirstOrDefault(p => p.CurrencyId == currency);
            if (peg != null && peg.PeggedTo.HasValue && peg.Rate.HasValue)
            {
                var anchorRate = await GetBaseRate(peg.PeggedTo.Value, date, source, frequency);
                if (anchorRate.HasValue)
                {
                    // Rate is stored as (1 Peg = X Anchor). 
                    // We want (1 BankBase = Y Peg).
                    // We have (1 BankBase = Z Anchor).
                    // Y = Z / X.
                    var derivedRate = anchorRate.Value / peg.Rate.Value;

                    _rateCache.SetRate(currency, date, source, frequency, derivedRate);
                    return derivedRate;
                }
            }

            return null;
        }

        private async Task<decimal?> GetRawBaseRate(
            CurrencyTypes currency,
            DateTime date,
            ExchangeRateSources source,
            ExchangeRateFrequencies frequency)
        {
            // This method handles the actual persistence and fetching logic 
            // without worrying about inversion or pegs.

            // Check Repository
            var dbRate = await _repository.GetRateAsync(currency, date, source, frequency);
            if (dbRate.HasValue) return dbRate.Value;

            // Fetch from Provider (with Locking)
            var lockKey = $"{source}_{frequency}_{date:yyyyMMdd}";
            var semaphore = _locks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));

            await semaphore.WaitAsync();
            try
            {
                // Double-check repo after lock
                dbRate = await _repository.GetRateAsync(currency, date, source, frequency);
                if (dbRate.HasValue) return dbRate.Value;

                // FETCH FROM PROVIDER
                var fetchResult = await FetchAndStoreRatesAsync(date, source, frequency);

                if (fetchResult)
                {
                    dbRate = await _repository.GetRateAsync(currency, date, source, frequency);
                    if (dbRate.HasValue) return dbRate.Value;
                }

                // Try Fallback (Most Recent)
                var fallbackRate = await _repository.GetClosestRateAsync(currency, date, source, frequency);
                if (fallbackRate.HasValue) return fallbackRate.Value;

                return null;
            }
            finally
            {
                semaphore.Release();
            }
        }

        private async Task<bool> FetchAndStoreRatesAsync(DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
            try
            {
                var provider = _providerFactory.GetExchangeRateProvider(source);
                var emptyRates = new List<Core.Entities.ExchangeRate>();
                IEnumerable<Core.Entities.ExchangeRate> rates = emptyRates;

                var startOfMonth = new DateTime(date.Year, date.Month, 1);
                var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);
                
                if (endOfMonth > DateTime.UtcNow.Date) endOfMonth = DateTime.UtcNow.Date;
                if (startOfMonth > endOfMonth) startOfMonth = endOfMonth; 

                switch (frequency)
                {
                     case ExchangeRateFrequencies.Daily:
                        if (provider is IDailyExchangeRateProvider daily)
                            rates = daily.GetHistoricalDailyFxRates(startOfMonth, endOfMonth);
                        break;
                     case ExchangeRateFrequencies.Monthly:
                        if (provider is IMonthlyExchangeRateProvider monthly)
                            rates = monthly.GetHistoricalMonthlyFxRates(startOfMonth, endOfMonth);
                        break;
                     case ExchangeRateFrequencies.Weekly:
                        if (provider is IWeeklyExchangeRateProvider weekly)
                            rates = weekly.GetHistoricalWeeklyFxRates(startOfMonth, endOfMonth);
                        break;
                     case ExchangeRateFrequencies.BiWeekly:
                        if (provider is IBiWeeklyExchangeRateProvider biWeekly)
                            rates = biWeekly.GetHistoricalBiWeeklyFxRates(startOfMonth, endOfMonth);
                        break;
                }

                var rateList = rates.ToList();
                if (rateList.Any())
                {
                    await _repository.SaveRatesAsync(rateList);
                    foreach(var r in rateList)
                    {
                        if (r.CurrencyId.HasValue && r.Date.HasValue && r.Rate.HasValue)
                        {
                            _rateCache.SetRate(r.CurrencyId.Value, r.Date.Value, source, frequency, r.Rate.Value);
                        }
                    }
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to fetch rates from provider {Source}", source);
                return false;
            }
        }
    }
}
