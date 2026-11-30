namespace ExoddusMod.Core
{
    /// <summary>The test key's game speed: x1, x2, x5, x10, then x1 again.</summary>
    public sealed class GameSpeed
    {
        private static readonly float[] Steps = { 1f, 2f, 5f, 10f };
        private int _step;
        private bool _restore;

        public float Multiplier => Steps[_step];

        public float Next()
        {
            _step = (_step + 1) % Steps.Length;
            _restore = _step == 0;
            return Multiplier;
        }

        /// <summary>
        /// The time scale to set this frame, or null to leave it alone. A paused game (0) is never touched, and
        /// at x1 the game is only restored once, so that its own slow motion keeps working.
        /// </summary>
        public float? ValueToApply(float current)
        {
            if (current <= 0f) return null;
            if (_step == 0)
            {
                if (!_restore) return null;
                _restore = false;
                return 1f;
            }
            return current == Multiplier ? null : Multiplier;
        }
    }
}
