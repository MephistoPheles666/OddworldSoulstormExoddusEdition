using System;
using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>Chanting jumps to a slig by itself only when the player could not steer the ball to any slig on screen.</summary>
    public static class PossessionMode
    {
        /// <summary>This much nearer to or farther from the camera than Abe is another lane.</summary>
        public const float LaneDepth = 8f;

        public static bool IsOffLane(float abeDepth, float sligDepth) => Math.Abs(sligDepth - abeDepth) >= LaneDepth;

        /// <summary>
        /// The targets to jump to: the visible ones if all of them are off Abe's lane; none (the player steers the
        /// ball as usual) as soon as one visible slig is in it.
        /// </summary>
        public static IReadOnlyList<int> AutoTargets(float abeDepth, IReadOnlyList<ScreenPoint> sligs,
            IReadOnlyList<int> visibleOrder, bool manualTargetPresent = false)
            => !manualTargetPresent && visibleOrder.All(i => IsOffLane(abeDepth, sligs[i].Depth)) ? visibleOrder : Array.Empty<int>();
    }
}
