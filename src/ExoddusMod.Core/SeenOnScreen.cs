#nullable enable
using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    /// <summary>
    /// The game is played on the picture, but its things stand at different depths: some zapper orbs hang a few units
    /// behind the lane the throws fly in. A throw that crosses such an orb on screen never gets near it in the world.
    /// This brings the orb forward along the camera's line of sight to the depth of the thing flying past, where it
    /// covers the same spot of the screen.
    /// </summary>
    public static class SeenOnScreen
    {
        /// <summary>Farther apart in depth than this, two things are on different platforms, whatever they cover.</summary>
        public const float MaxDepthApart = 5f;

        /// <returns>Where the target is seen at the depth of <paramref name="level"/>, and by what factor its size
        /// changes to look the same there; null if it is behind the camera or too far off in depth.</returns>
        public static (Vector3 Where, float Scale)? AtDepthOf(Vector3 camera, Vector3 looking, Vector3 target,
            Vector3 level)
        {
            var forward = Vector3.Normalize(looking);
            var targetDepth = Vector3.Dot(target - camera, forward);
            var levelDepth = Vector3.Dot(level - camera, forward);
            if (targetDepth <= 0f || levelDepth <= 0f || Math.Abs(targetDepth - levelDepth) > MaxDepthApart) return null;

            var scale = levelDepth / targetDepth;
            return (camera + (target - camera) * scale, scale);
        }
    }
}
