using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ExchangeRate.Core.Enums;

namespace ExchangeRate.Core.Interfaces
{
    public interface IExchangeRateRepository
    {
        /// <summary>
        /// Gets a rate directly from persistence.
        /// </summary>
        Task<decimal?> GetRateAsync(
            CurrencyTypes currency, 
            DateTime date, 
            ExchangeRateSources source, 
            ExchangeRateFrequencies frequency);

        Task<decimal?> GetClosestRateAsync(
            CurrencyTypes currency, 
            DateTime date, 
            ExchangeRateSources source, 
            ExchangeRateFrequencies frequency);

        /// <summary>
        /// Saves a collection of rates to persistence.
        /// </summary>
        Task SaveRatesAsync(IEnumerable<Entities.ExchangeRate> rates);

        /// <summary>
        /// Gets the minimum date available in persistence for a source/frequency.
        /// </summary>
        Task<DateTime?> GetMinDateAsync(ExchangeRateSources source, ExchangeRateFrequencies frequency);
    }
}
