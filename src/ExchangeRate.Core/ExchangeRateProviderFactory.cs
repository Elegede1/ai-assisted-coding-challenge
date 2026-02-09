using System;
using System.Collections.Generic;
using System.Linq;
using ExchangeRate.Core.Enums;
using ExchangeRate.Core.Interfaces;
using ExchangeRate.Core.Interfaces.Providers;

namespace ExchangeRate.Core
{
    class ExchangeRateProviderFactory : IExchangeRateProviderFactory
    {
        private readonly List<IExchangeRateProvider> _exchangeRateProviders;
        public ExchangeRateProviderFactory(IEnumerable<IExchangeRateProvider> exchangeRateProviders)
        {
            _exchangeRateProviders = exchangeRateProviders.ToList();
        }

        public IExchangeRateProvider GetExchangeRateProvider(ExchangeRateSources source)
        {
            var provider = _exchangeRateProviders.FirstOrDefault(x => x.Source == source);

            if (provider is null)
            {
                throw new NotSupportedException($"Source {source} is not supported.");
            }

            return provider;
        }

        public bool TryGetExchangeRateProviderByCurrency(CurrencyTypes currency, out IExchangeRateProvider provider)
        {
            provider = _exchangeRateProviders.FirstOrDefault(x => x.Currency == currency);
            return provider != null;
        }

        public IEnumerable<ExchangeRateSources> ListExchangeRateSources() => _exchangeRateProviders.Select(x => x.Source);
    }
}
