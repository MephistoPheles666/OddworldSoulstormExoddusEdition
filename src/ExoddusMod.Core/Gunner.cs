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
        /// <summary>
        /// How far the body may lean from side-on towards the camera. The game's aiming works relative to the
        /// body and starts to flap between aiming and turning when the body points much further out (seen in play:
        /// fine up to about 30 degrees, broken near 90). The bullets go to the aimed spot regardless.
        /// </summary>
        public const float MaxTiltDegrees = 25f;

        // A spot this close to straight ahead or behind (as a share of its level distance) says nothing about a side.
        private const float KeepSideWithin = 0.15f;

        /// <summary>The level direction along the platform that is "right" for the player.</summary>
        public static Vector3 ScreenRight(Vector3 laneNormal, Vector3 cameraRight)
        {
            var along = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, laneNormal));
            return Vector3.Dot(along, cameraRight) >= 0f ? along : -along;
        }

        /// <summary>
        /// The level direction to face, or null to leave it as it is. With a spot aimed at, the spot decides the
        /// side, and at the near platform the body also leans towards it. Otherwise the left and right keys decide.
        /// </summary>
        public static Vector3? Facing(Vector3 slig, Vector3? spot, bool atNearPlatform, Vector3 screenRight,
            bool leftKey, bool rightKey, Vector3? current = null)
        {
            if (spot == null)
            {
                if (leftKey == rightKey) return null;
                return rightKey ? screenRight : -screenRight;
            }

            var way = spot.Value - slig;
            var level = new Vector3(way.X, 0f, way.Z);
            var distance = level.Length();
            if (distance < 0.01f) return null;

            var along = Vector3.Dot(level, screenRight);
            bool toTheRight;
            if (current != null && Math.Abs(along) < KeepSideWithin * distance)
                toTheRight = Vector3.Dot(current.Value, screenRight) >= 0f;
            else if (along == 0f)
                return null;
            else
                toTheRight = along > 0f;

            var side = toTheRight ? screenRight : -screenRight;
            return atNearPlatform ? Lean(side, level / distance) : side;
        }

        /// <summary>
        /// The game stores which way a character faces as "along its platform path or against it", and aims by that,
        /// not by the body. This is the value that matches a body heading.
        /// </summary>
        public static bool FacesAlongPath(Vector3 heading, Vector3 pathDirection)
            => heading.X * pathDirection.X + heading.Z * pathDirection.Z > 0f;

        private static Vector3 Lean(Vector3 side, Vector3 towards)
        {
            var across = towards - side * Vector3.Dot(towards, side);
            if (across.LengthSquared() < 1e-6f) return side;
            var angle = Math.Min(MathF.Acos(Math.Clamp(Vector3.Dot(side, towards), -1f, 1f)),
                MaxTiltDegrees * MathF.PI / 180f);
            return Vector3.Normalize(side * MathF.Cos(angle) + Vector3.Normalize(across) * MathF.Sin(angle));
        }
    }
}
