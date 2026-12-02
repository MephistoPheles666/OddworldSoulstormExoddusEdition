using System;

namespace ExoddusMod.Core
{
    /// <summary>The chant that reached the cloud cannot also explode it. A fresh, sustained press is required.</summary>
    public sealed class GasDetonationHold
    {
        public const float Seconds = 0.8f;
        private bool _needsRelease = true;
        private bool _fired;
        private float _held;
        public bool Charging => !_needsRelease && !_fired && _held > 0f;
        public void Reset() { _needsRelease = true; _fired = false; _held = 0f; }
        public bool Step(bool pressed, float seconds)
        {
            if (!pressed) { _needsRelease = false; _held = 0f; return false; }
            if (_needsRelease || _fired) return false;
            _held += Math.Max(0f, seconds);
            if (_held < Seconds) return false;
            _fired = true;
            return true;
        }
    }
}
