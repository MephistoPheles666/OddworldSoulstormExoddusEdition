using System;
using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>A position as the camera sees it: X and Y run 0..1 across the screen, Depth is positive in front.</summary>
    public readonly record struct ScreenPoint(float X, float Y, float Depth)
    {
        public bool IsVisible => IsWithin(0f);

        /// <summary>On the screen, or no farther outside it than <paramref name="margin"/> screens.</summary>
        public bool IsWithin(float margin)
            => Depth > 0f && X >= -margin && X <= 1f + margin && Y >= -margin && Y <= 1f + margin;
    }

    public static class TargetChoice
    {
        /// <summary>
        /// The visible candidates, nearest to Abe first, measured on the screen: how deep in the scene something
        /// stands does not count, and neither does anything in between.
        /// </summary>
        public static IReadOnlyList<int> Order(ScreenPoint abe, IReadOnlyList<ScreenPoint> candidates, float aspect,
            float margin = 0f)
            => Enumerable.Range(0, candidates.Count)
                .Where(i => candidates[i].IsWithin(margin))
                .OrderBy(i => Distance(abe, candidates[i], aspect))
                .ToArray();

        /// <summary>How far outside the picture a slig may stand and still be taken, in screens.</summary>
        public const float OffScreenMargin = 0.5f;

        /// <summary>The ones on screen; only if there is none, those just outside it (a floor above or below).</summary>
        public static IReadOnlyList<int> Reachable(ScreenPoint abe, IReadOnlyList<ScreenPoint> candidates, float aspect)
        {
            var seen = Order(abe, candidates, aspect);
            return seen.Count > 0 ? seen : Order(abe, candidates, aspect, OffScreenMargin);
        }

        // The screen is wider than it is tall: scale X so that both directions are measured in the same unit.
        private static double Distance(ScreenPoint a, ScreenPoint b, float aspect)
        {
            var dx = (b.X - a.X) * aspect;
            var dy = b.Y - a.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
