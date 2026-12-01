namespace ExoddusMod.Core
{
    /// <summary>
    /// Foam from the fire extinguisher is a stream of single drops. Six seconds of it all together freeze a ground
    /// mine for half a minute: it stands inert, and then it works again.
    /// </summary>
    public sealed class FoamClock
    {
        private readonly FlameClock _drops = new FlameClock();
        private float? _frozenAt;

        public float Sprayed { get; private set; }

        public void DropArrived(float time) => _drops.DropArrived(time);

        /// <returns>True the one time the sixth second of foam is full.</returns>
        public bool Add(float time, float seconds)
        {
            if (_frozenAt != null || !_drops.IsBurningAt(time)) return false;
            Sprayed += seconds;
            if (Sprayed < MineRules.FoamSeconds) return false;
            _frozenAt = time;
            return true;
        }

        public bool Frozen(float time) => _frozenAt != null && time - _frozenAt.Value < MineRules.FrozenSeconds;

        public void Reset()
        {
            Sprayed = 0f;
            _frozenAt = null;
        }
    }
}
