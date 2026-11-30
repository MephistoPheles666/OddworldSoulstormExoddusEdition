using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    public readonly record struct ForegroundShot(Vector3 Velocity, float ClearDistance, float LifeTime);

    /// <summary>
    /// A distant slig aiming by hand at Abe's platform: crouch key (S or X) plus the right mouse button, the mouse
    /// picks the spot, the game's own fire button shoots.
    /// </summary>
    public static class ForegroundAim
    {
        /// <summary>This close to the aimed spot the bullet starts hitting scenery again.</summary>
        public const float HitWindow = 3f;

        private const float FlightBeyondTarget = 1f;   // seconds the bullet may keep flying past the spot

        public static bool Active(bool distantSlig, bool sKey, bool xKey, bool rightButton)
            => distantSlig && (sKey || xKey) && rightButton;

        /// <summary>Where a ray through the mouse pointer meets the plane at Abe's depth; null if it never does.</summary>
        public static Vector3? PointOnPlane(Vector3 rayOrigin, Vector3 rayDirection, Vector3 planePoint, Vector3 planeNormal)
        {
            var closing = Vector3.Dot(rayDirection, planeNormal);
            if (Math.Abs(closing) < 1e-6f) return null;
            var along = Vector3.Dot(planePoint - rayOrigin, planeNormal) / closing;
            return along > 0f ? rayOrigin + rayDirection * along : (Vector3?)null;
        }

        public static ForegroundShot Shot(Vector3 muzzle, Vector3 target, float speed)
        {
            var way = target - muzzle;
            var distance = way.Length();
            var direction = distance > 0f ? way / distance : Vector3.UnitX;
            return new ForegroundShot(direction * speed, Math.Max(0f, distance - HitWindow),
                distance / Math.Max(speed, 1f) + FlightBeyondTarget);
        }
    }
}
