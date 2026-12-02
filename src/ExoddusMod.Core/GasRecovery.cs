using System;
namespace ExoddusMod.Core
{
    /// <summary>A gas victim speaks once, after a real knockdown and a stable return to the ground.</summary>
    public sealed class GasRecovery
    {
        private bool _fell, _finished;
        private float _age, _upright;
        public bool Finished => _finished;
        public bool Step(float seconds, bool alive, bool down, bool grounded)
        {
            if (_finished) return false;
            seconds = Math.Max(0f, seconds);
            _age += seconds;
            if (!alive || _age > 45f) { _finished = true; return false; }
            if (down) { _fell = true; _upright = 0f; return false; }
            if (!_fell || !grounded) { _upright = 0f; return false; }
            _upright += seconds;
            if (_upright < 0.2f) return false;
            _finished = true;
            return true;
        }
    }
}
