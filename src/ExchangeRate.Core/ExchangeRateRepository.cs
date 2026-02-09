using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ExchangeRate.Core.Enums;
using ExchangeRate.Core.Interfaces;
using ExchangeRate.Core.Infrastructure;
using Microsoft.Extensions.Logging;

namespace ExchangeRate.Core
{
    public class ExchangeRateRepository : IExchangeRateRepository
    {
        private readonly IExchangeRateDataStore _dataStore;
        private readonly ILogger<ExchangeRateRepository> _logger;

        public ExchangeRateRepository(IExchangeRateDataStore dataStore, ILogger<ExchangeRateRepository> logger)
        {
            _dataStore = dataStore ?? throw new ArgumentNullException(nameof(dataStore));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public Task<decimal?> GetRateAsync(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
            try
            {
                var rate = _dataStore.ExchangeRates
                    .Where(r => r.CurrencyId == currency && r.Date == date && r.Source == source && r.Frequency == frequency)
                    .Select(r => r.Rate)
                    .FirstOrDefault();

                return Task.FromResult(rate);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving rate from data store: {Currency} {Date} {Source} {Frequency}", currency, date, source, frequency);
                throw;
            }
        }

        public Task<decimal?> GetClosestRateAsync(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
            try
            {
                var rate = _dataStore.ExchangeRates
                    .Where(r => r.CurrencyId == currency && r.Date <= date && r.Source == source && r.Frequency == frequency)
                    .OrderByDescending(r => r.Date)
                    .Select(r => r.Rate)
                    .FirstOrDefault();

                return Task.FromResult(rate);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving closet rate from data store: {Currency} {Date} {Source} {Frequency}", currency, date, source, frequency);
                throw;
            }
        }

        public async Task SaveRatesAsync(IEnumerable<Entities.ExchangeRate> rates)
        {
            if (rates == null || !rates.Any())
                return;

            try
            {
                await _dataStore.SaveExchangeRatesAsync(rates);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving rates to data store. Count: {Count}", rates.Count());
                throw;
            }
        }

        public Task<DateTime?> GetMinDateAsync(ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
             try
            {
                var minDate = _dataStore.ExchangeRates
                    .Where(r => r.Source == source && r.Frequency == frequency)
                    .OrderBy(r => r.Date)
                    .Select(r => r.Date)
                    .FirstOrDefault();

                return Task.FromResult(minDate);
            }
            catch (Exception ex)
            {
                 _logger.LogError(ex, "Error retrieving min date from data store: {Source} {Frequency}", source, frequency);
                 throw;
            }
        }
    }
}
