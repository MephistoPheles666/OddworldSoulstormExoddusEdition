using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    public readonly record struct ForegroundShot(Vector3 Start, Vector3 Velocity, float LifeTime);

    /// <summary>
    /// A distant slig aiming by hand at Abe's platform: crouch key (S or X) plus the right mouse button, the mouse
    /// picks the spot, the game's own fire button shoots.
    /// </summary>
    public static class ForegroundAim
    {
        /// <summary>The bullet is picked up this far short of the aimed spot and flies on from there.</summary>
        public const float HitWindow = 3f;

        private const float FlightTime = 1f;          // seconds the bullet may keep flying
        private const float FacingTheCamera = 0.8f;   // above this alignment Abe's heading says nothing of the platform

        public static bool Active(bool distantSlig, bool sKey, bool xKey, bool rightButton)
            => distantSlig && (sKey || xKey) && rightButton;

        /// <summary>
        /// Normal of the upright plane Abe's platform runs in. Abe faces along his platform; if he happens to face
        /// into or out of the screen, the camera's own direction (levelled) is the best there is.
        /// </summary>
        public static Vector3 LaneNormal(Vector3 abeForward, Vector3 cameraForward)
        {
            var heading = Level(abeForward);
            var view = Level(cameraForward);
            if (heading == Vector3.Zero || Math.Abs(Vector3.Dot(heading, view)) > FacingTheCamera) return view;
            return Vector3.Normalize(Vector3.Cross(Vector3.UnitY, heading));
        }

        /// <summary>Where a ray through the mouse pointer meets that plane; null if it never does.</summary>
        public static Vector3? PointOnPlane(Vector3 rayOrigin, Vector3 rayDirection, Vector3 planePoint, Vector3 planeNormal)
        {
            var closing = Vector3.Dot(rayDirection, planeNormal);
            if (Math.Abs(closing) < 1e-6f) return null;
            var along = Vector3.Dot(planePoint - rayOrigin, planeNormal) / closing;
            return along > 0f ? rayOrigin + rayDirection * along : (Vector3?)null;
        }

        // The game stops a bullet at the first solid thing, the slig's own platform included, so the bullet is moved
        // along its straight line to just short of the spot.
        public static ForegroundShot Shot(Vector3 muzzle, Vector3 target, float speed)
        {
            var way = target - muzzle;
            var distance = way.Length();
            var direction = distance > 0f ? way / distance : Vector3.UnitX;
            var start = distance > HitWindow ? target - direction * HitWindow : muzzle;
            return new ForegroundShot(start, direction * speed, FlightTime);
        }

        private static Vector3 Level(Vector3 v)
        {
            var level = new Vector3(v.X, 0f, v.Z);
            return level.LengthSquared() < 1e-6f ? Vector3.Zero : Vector3.Normalize(level);
        }
    }
}
