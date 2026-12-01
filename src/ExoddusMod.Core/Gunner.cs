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

        /// <summary>A pointer this close to straight above or below the slig (share of the screen width) says nothing
        /// about a side.</summary>
        public const float KeepSideAcross = 0.008f;

        /// <summary>
        /// While aiming, the game sends a slig into a turn the moment the sideways part of its aim points to the other
        /// side than the one it faces, with no margin: aiming near straight down it can flip between turning and
        /// aiming for good. The side of the gunner is decided by the mod, so the game's test is given the same sideways
        /// part on the facing side.
        /// </summary>
        public static float AimAcrossThatKeepsFacing(float aimAcross, bool facingRight)
            => facingRight ? Math.Abs(aimAcross) : -Math.Abs(aimAcross);

        /// <summary>The level direction along the platform that is "right" for the player.</summary>
        public static Vector3 ScreenRight(Vector3 laneNormal, Vector3 cameraRight)
        {
            var along = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, laneNormal));
            return Vector3.Dot(along, cameraRight) >= 0f ? along : -along;
        }

        /// <summary>
        /// The level direction to face, or null to leave it as it is. While aiming, the side the pointer is on
        /// decides (<paramref name="pointerAcross"/>: pointer minus slig on screen, as a share of the width) — the
        /// same measure the game's aiming uses; where the spot lies in the world can say otherwise, because the
        /// camera stands at an angle. At the near platform the body also leans towards the spot. Without a spot the
        /// left and right keys decide.
        /// </summary>
        public static Vector3? Facing(Vector3 slig, Vector3? spot, bool atNearPlatform, Vector3 screenRight,
            bool leftKey, bool rightKey, float pointerAcross = 0f, Vector3? current = null)
        {
            if (spot == null)
            {
                if (leftKey == rightKey) return null;
                return rightKey ? screenRight : -screenRight;
            }

            bool toTheRight;
            if (current != null && Math.Abs(pointerAcross) < KeepSideAcross)
                toTheRight = Vector3.Dot(current.Value, screenRight) >= 0f;
            else if (pointerAcross == 0f)
                return null;
            else
                toTheRight = pointerAcross > 0f;

            var side = toTheRight ? screenRight : -screenRight;
            var way = spot.Value - slig;
            var level = new Vector3(way.X, 0f, way.Z);
            var distance = level.Length();
            return atNearPlatform && distance >= 0.01f ? Lean(side, level / distance) : side;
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
