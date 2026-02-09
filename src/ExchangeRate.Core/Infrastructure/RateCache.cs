using System;
using Microsoft.Extensions.Caching.Memory;
using ExchangeRate.Core.Enums;
using ExchangeRate.Core.Interfaces;

namespace ExchangeRate.Core.Infrastructure
{
    public class RateCache : IRateCache
    {
        private readonly IMemoryCache _memoryCache;
        private readonly TimeSpan _slidingExpiration = TimeSpan.FromHours(24);
        private readonly TimeSpan _negativeCacheExpiration = TimeSpan.FromHours(1);

        public RateCache(IMemoryCache memoryCache)
        {
            _memoryCache = memoryCache ?? throw new ArgumentNullException(nameof(memoryCache));
        }

        public decimal? GetRate(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
            if (_memoryCache.TryGetValue(GetCacheKey(currency, date, source, frequency), out decimal rate))
            {
                return rate;
            }
            return null;
        }

        public void SetRate(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency, decimal rate)
        {
            var cacheOptions = new MemoryCacheEntryOptions()
                .SetSlidingExpiration(_slidingExpiration);

            _memoryCache.Set(GetCacheKey(currency, date, source, frequency), rate, cacheOptions);
        }

        public void SetMissingRate(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
             var cacheOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(_negativeCacheExpiration);
            
            _memoryCache.Set(GetMissingCacheKey(currency, date, source, frequency), true, cacheOptions);
        }

        public bool IsRateMissing(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
            return _memoryCache.TryGetValue(GetMissingCacheKey(currency, date, source, frequency), out bool _);
        }

        private string GetCacheKey(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
            return $"Rate_{source}_{frequency}_{currency}_{date:yyyyMMdd}";
        }

        private string GetMissingCacheKey(CurrencyTypes currency, DateTime date, ExchangeRateSources source, ExchangeRateFrequencies frequency)
        {
            return $"Missing_{source}_{frequency}_{currency}_{date:yyyyMMdd}";
        }
    }
}
