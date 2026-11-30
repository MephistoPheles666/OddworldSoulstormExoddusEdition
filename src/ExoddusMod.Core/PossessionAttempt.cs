#nullable enable
using System.Collections.Generic;

namespace ExoddusMod.Core
{
    /// <summary>Gives each target a number of frames in turn, then gives up.</summary>
    public sealed class PossessionAttempt
    {
        private readonly int _framesPerTarget;
        private IReadOnlyList<int>? _order;
        private int _frame;

        public PossessionAttempt(int framesPerTarget)
        {
            _framesPerTarget = framesPerTarget;
        }

        public bool Active => _order != null;

        public void Start(IReadOnlyList<int> order)
        {
            _order = order.Count > 0 ? order : null;
            _frame = 0;
        }

        /// <summary>The target to try on this frame; null once every target has had its turn.</summary>
        public int? NextFrame()
        {
            if (_order == null) return null;
            var position = _frame / _framesPerTarget;
            if (position >= _order.Count)
            {
                Stop();
                return null;
            }
            _frame++;
            return _order[position];
        }

        public void Stop() => _order = null;
    }
}
