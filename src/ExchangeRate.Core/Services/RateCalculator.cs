using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ExchangeRate.Core.Enums;
using ExchangeRate.Core.Entities;
using ExchangeRate.Core.Interfaces;
using FluentResults;
using ExchangeRate.Core.Infrastructure;

namespace ExchangeRate.Core.Services
{
    public class RateCalculator : IRateCalculator
    {
        private readonly Dictionary<CurrencyTypes, PeggedCurrency> _peggedCurrencies;

        public RateCalculator(IExchangeRateDataStore dataStore)
        {
            _peggedCurrencies = dataStore.GetPeggedCurrencies()
                .ToDictionary(x => x.CurrencyId!.Value);
        }

        public async Task<Result<decimal>> CalculateRateAsync(
            CurrencyTypes fromCurrency,
            CurrencyTypes toCurrency,
            DateTime date,
            ExchangeRateSources source,
            ExchangeRateFrequencies frequency,
            CurrencyTypes? providerBaseCurrency,
            QuoteTypes quoteType,
            Func<CurrencyTypes, DateTime, Task<decimal?>> getBaseRateAsync)
        {
             if (fromCurrency == toCurrency)
                return Result.Ok(1m);

            // 1. Resolve Pegged Currencies
            if (_peggedCurrencies.TryGetValue(fromCurrency, out var fromPeg))
            {
                 // Rate(From->To) = Rate(From->Anchor) * Rate(Anchor->To)
                 var anchorRateResult = await CalculateRateAsync(fromPeg.PeggedTo!.Value, toCurrency, date, source, frequency, providerBaseCurrency, quoteType, getBaseRateAsync);
                 if (anchorRateResult.IsSuccess)
                 {
                     return Result.Ok(fromPeg.Rate!.Value * anchorRateResult.Value);
                 }
            }

            if (_peggedCurrencies.TryGetValue(toCurrency, out var toPeg))
            {
                // Rate(From->To) = Rate(From->Anchor) * Rate(Anchor->To)
                // Rate(Anchor->To) = 1 / Rate(To->Anchor)
                var anchorRateResult = await CalculateRateAsync(fromCurrency, toPeg.PeggedTo!.Value, date, source, frequency, providerBaseCurrency, quoteType, getBaseRateAsync);
                if (anchorRateResult.IsSuccess)
                {
                     return Result.Ok(anchorRateResult.Value / toPeg.Rate!.Value);
                }
            }
            
            // 2. Triangulation (Cross-Currency) via Provider Base Currency
            if (providerBaseCurrency.HasValue && fromCurrency != providerBaseCurrency.Value && toCurrency != providerBaseCurrency.Value)
            {
                var fromToBase = await CalculateRateAsync(fromCurrency, providerBaseCurrency.Value, date, source, frequency, providerBaseCurrency, quoteType, getBaseRateAsync);
                var baseToTo = await CalculateRateAsync(providerBaseCurrency.Value, toCurrency, date, source, frequency, providerBaseCurrency, quoteType, getBaseRateAsync);

                if (fromToBase.IsSuccess && baseToTo.IsSuccess)
                {
                    return Result.Ok(fromToBase.Value * baseToTo.Value);
                }
            }

            // 3. Provider Base Currency Logic (Direct vs Indirect)
            if (providerBaseCurrency.HasValue)
            {
                if (fromCurrency == providerBaseCurrency.Value)
                {
                     // Wanted: Base -> To.
                     var rate = await getBaseRateAsync(toCurrency, date);
                     if (rate.HasValue)
                     {
                         return quoteType == QuoteTypes.Indirect 
                            ? Result.Ok(rate.Value)      // Stored: Base -> To
                            : Result.Ok(1m / rate.Value); // Stored: To -> Base
                     }
                }
                else if (toCurrency == providerBaseCurrency.Value)
                {
                     // Wanted: From -> Base.
                     var rate = await getBaseRateAsync(fromCurrency, date);
                     if (rate.HasValue)
                     {
                         return quoteType == QuoteTypes.Indirect
                            ? Result.Ok(1m / rate.Value) // Stored: Base -> From
                            : Result.Ok(rate.Value);      // Stored: From -> Base
                     }
                }
            }

            // 4. Try to get direct rate from callback (Fallback)
            var directRate = await getBaseRateAsync(fromCurrency, date); 
            
            if (directRate.HasValue)
                return Result.Ok(directRate.Value);

            return Result.Fail(new Error($"Rate not found for {fromCurrency} to {toCurrency} on {date:yyyy-MM-dd}"));
        }
    }
}
