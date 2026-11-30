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

        /// <summary>A new ball counts a delay down first and does not look for anything until it is below zero.</summary>
        public static bool BallIsSearching(float activationDelay) => activationDelay < 0f;

        /// <summary>
        /// The target for this frame of the ball. While the ball is not searching yet this is null and no target's
        /// turn is used up; check <see cref="Active"/> to tell that apart from having given up.
        /// </summary>
        public int? TargetFor(float activationDelay) => BallIsSearching(activationDelay) ? NextFrame() : null;
    }
}
