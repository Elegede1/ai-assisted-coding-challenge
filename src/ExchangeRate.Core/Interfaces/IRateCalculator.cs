using System;
using System.Collections.Generic;
using ExchangeRate.Core.Enums;
using FluentResults;

namespace ExchangeRate.Core.Interfaces
{
    public interface IRateCalculator
    {
        /// <summary>
        /// Calculates the cross currency rate or handles pegged currency logic.
        /// Recursively resolves dependencies using the provided rate lookup function.
        /// </summary>
        Task<Result<decimal>> CalculateRateAsync(
            CurrencyTypes fromCurrency,
            CurrencyTypes toCurrency,
            DateTime date,
            ExchangeRateSources source,
            ExchangeRateFrequencies frequency,
            CurrencyTypes? providerBaseCurrency,
            QuoteTypes quoteType,
            Func<CurrencyTypes, DateTime, Task<decimal?>> getBaseRateAsync);
    }
}
