using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>
    /// Makes one flight count once for one target, however many frames it spends there. The game reuses the same
    /// object for the next throw as soon as one has broken or vanished, so what is remembered must be forgotten
    /// when an object's flight ends, or the next throw passes for the old one.
    /// </summary>
    public sealed class ContactMemory
    {
        private readonly float _same;
        private readonly Dictionary<(int Thing, int Target), float> _seen = new Dictionary<(int, int), float>();

        public ContactMemory(float sameContactSeconds) => _same = sameContactSeconds;

        public bool First(int thing, int target, float now)
        {
            if (_seen.TryGetValue((thing, target), out var last) && now - last < _same) return false;
            _seen[(thing, target)] = now;
            return true;
        }

        public void Forget(int thing)
        {
            foreach (var key in _seen.Keys.Where(key => key.Thing == thing).ToList()) _seen.Remove(key);
        }
    }
}
