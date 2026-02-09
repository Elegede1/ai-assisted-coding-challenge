using System;
using ExchangeRate.Core.Enums;
using FluentResults;

namespace ExchangeRate.Core.Interfaces
{
    public interface IExchangeRateService
    {
        /// <summary>
        /// Gets the exchange rate. 
        /// Orchestrates Cache -> DB -> Provider flow.
        /// </summary>
        /// <param name="fromCurrency">Source currency.</param>
        /// <param name="toCurrency">Target currency.</param>
        /// <param name="date">Date of the rate.</param>
        /// <param name="source">Optional source preference. If null, automatically resolved.</param>
        /// <param name="frequency">Optional frequency preference. If null, automatically resolved.</param>
        /// <returns>The exchange rate or failure.</returns>
        Result<decimal> GetRate(
            CurrencyTypes fromCurrency, 
            CurrencyTypes toCurrency, 
            DateTime date, 
            ExchangeRateSources? source = null, 
            ExchangeRateFrequencies? frequency = null);

        /// <summary>
        /// Gets the exchange rate using string currency codes.
        /// </summary>
        Result<decimal> GetRate(
            string fromCurrencyCode, 
            string toCurrencyCode, 
            DateTime date, 
            ExchangeRateSources? source = null, 
            ExchangeRateFrequencies? frequency = null);
    }
}
