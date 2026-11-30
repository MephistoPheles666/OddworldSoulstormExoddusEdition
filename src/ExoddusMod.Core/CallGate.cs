using System.Collections.Generic;

namespace ExoddusMod.Core
{
    /// <summary>Log throttle: per key, the first N calls pass, then at most one per interval.</summary>
    public sealed class CallGate
    {
        private sealed class Entry
        {
            public int Passed;
            public int Suppressed;
            public double LastPass;
        }

        private readonly int _firstN;
        private readonly double _intervalSeconds;
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();

        public CallGate(int firstN, double intervalSeconds)
        {
            _firstN = firstN;
            _intervalSeconds = intervalSeconds;
        }

        public bool ShouldLog(string key, double nowSeconds, out int suppressed)
        {
            if (!_entries.TryGetValue(key, out var entry))
                _entries[key] = entry = new Entry();

            if (entry.Passed >= _firstN && nowSeconds - entry.LastPass < _intervalSeconds)
            {
                entry.Suppressed++;
                suppressed = 0;
                return false;
            }

            if (entry.Passed < _firstN) entry.Passed++;
            entry.LastPass = nowSeconds;
            suppressed = entry.Suppressed;
            entry.Suppressed = 0;
            return true;
        }
    }
}
