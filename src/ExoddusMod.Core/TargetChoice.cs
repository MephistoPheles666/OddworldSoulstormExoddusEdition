using System;
using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>A position as the camera sees it: X and Y run 0..1 across the screen, Depth is positive in front.</summary>
    public readonly record struct ScreenPoint(float X, float Y, float Depth)
    {
        public bool IsVisible => Depth > 0f && X >= 0f && X <= 1f && Y >= 0f && Y <= 1f;
    }

    public static class TargetChoice
    {
        /// <summary>
        /// The visible candidates, nearest to Abe first, measured on the screen: how deep in the scene something
        /// stands does not count, and neither does anything in between.
        /// </summary>
        public static IReadOnlyList<int> Order(ScreenPoint abe, IReadOnlyList<ScreenPoint> candidates, float aspect)
            => Enumerable.Range(0, candidates.Count)
                .Where(i => candidates[i].IsVisible)
                .OrderBy(i => Distance(abe, candidates[i], aspect))
                .ToArray();

        // The screen is wider than it is tall: scale X so that both directions are measured in the same unit.
        private static double Distance(ScreenPoint a, ScreenPoint b, float aspect)
        {
            var dx = (b.X - a.X) * aspect;
            var dy = b.Y - a.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
