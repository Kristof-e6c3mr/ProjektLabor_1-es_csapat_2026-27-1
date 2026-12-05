using System.Collections.Concurrent;

namespace WebApi.Services
{
    public class KulcsKiemelesService
    {
        private readonly ConcurrentDictionary<int, DateTime> _kiemelesek = new();
        private readonly TimeProvider _timeProvider;

        public KulcsKiemelesService(TimeProvider? timeProvider = null)
        {
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public DateTime Kiemel(int kulcsId, TimeSpan? idotartam = null)
        {
            DateTime lejaratUtc = _timeProvider.GetUtcNow().UtcDateTime.Add(idotartam ?? TimeSpan.FromMinutes(1));
            _kiemelesek[kulcsId] = lejaratUtc;
            return lejaratUtc;
        }

        public DateTime? GetLejaratUtc(int kulcsId)
        {
            DateTime mostUtc = _timeProvider.GetUtcNow().UtcDateTime;
            if (_kiemelesek.TryGetValue(kulcsId, out DateTime lejaratUtc))
            {
                if (lejaratUtc > mostUtc)
                {
                    return lejaratUtc;
                }

                _kiemelesek.TryRemove(new KeyValuePair<int, DateTime>(kulcsId, lejaratUtc));
            }

            return null;
        }
    }
}