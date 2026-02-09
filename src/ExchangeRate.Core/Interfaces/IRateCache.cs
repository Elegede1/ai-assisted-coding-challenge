using System;
using ExchangeRate.Core.Enums;

namespace ExchangeRate.Core.Interfaces
{
    public interface IRateCache
    {
        /// <summary>
        /// Tries to get a rate from the cache.
        /// </summary>
        decimal? GetRate(
            CurrencyTypes currency, 
            DateTime date, 
            ExchangeRateSources source, 
            ExchangeRateFrequencies frequency);

        /// <summary>
        /// Sets a rate in the cache with default expiration policy.
        /// </summary>
        void SetRate(
            CurrencyTypes currency, 
            DateTime date, 
            ExchangeRateSources source, 
            ExchangeRateFrequencies frequency, 
            decimal rate);

        /// <summary>
        /// Tracks that a rate was not found (Negative Caching).
        /// </summary>
        void SetMissingRate(
             CurrencyTypes currency,
             DateTime date,
             ExchangeRateSources source,
             ExchangeRateFrequencies frequency);

        /// <summary>
        /// Checks if a rate is known to be missing (Negative Cache hit).
        /// </summary>
        bool IsRateMissing(
            CurrencyTypes currency,
            DateTime date,
            ExchangeRateSources source,
            ExchangeRateFrequencies frequency);
    }
}
