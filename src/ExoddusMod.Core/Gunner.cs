using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    /// <summary>
    /// A distant slig as a gunner: it stays on its spot, and which way it faces is decided here, in screen terms,
    /// instead of by the game's reading of the movement keys (which comes out mirrored on some platforms).
    /// </summary>
    public static class Gunner
    {
        /// <summary>The level direction along the platform that is "right" for the player.</summary>
        public static Vector3 ScreenRight(Vector3 laneNormal, Vector3 cameraRight)
        {
            var along = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, laneNormal));
            return Vector3.Dot(along, cameraRight) >= 0f ? along : -along;
        }

        /// <summary>
        /// The level direction to face, or null to leave it as it is. With a spot aimed at, the spot decides:
        /// sideways, the side it is on; at the near platform, straight towards it. Otherwise the left and right keys.
        /// </summary>
        public static Vector3? Facing(Vector3 slig, Vector3? spot, bool atNearPlatform, Vector3 screenRight,
            bool leftKey, bool rightKey)
        {
            if (spot == null)
            {
                if (leftKey == rightKey) return null;
                return rightKey ? screenRight : -screenRight;
            }

            var way = spot.Value - slig;
            if (!atNearPlatform)
            {
                var side = Vector3.Dot(way, screenRight);
                if (side == 0f) return null;
                return side > 0f ? screenRight : -screenRight;
            }

            var level = new Vector3(way.X, 0f, way.Z);
            return level.LengthSquared() < 1e-4f ? (Vector3?)null : Vector3.Normalize(level);
        }
    }
}
