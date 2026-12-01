using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    public readonly record struct ForegroundShot(Vector3 Start, Vector3 Velocity, float LifeTime);

    /// <summary>Something under the mouse pointer: how far along the pointer's ray, and how far off Abe's lane.</summary>
    public readonly record struct AimHit(float Along, float OffLane);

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

        public static bool Active(bool distantSlig, bool crouchKey, bool rightButton)
            => distantSlig && crouchKey && rightButton;

        /// <summary>Anything farther than this in front of or behind Abe's lane is scenery, not his platform.</summary>
        public const float PlatformHalfDepth = 5f;

        /// <summary>
        /// Index of what the pointer rests on near Abe's platform (the front-most such thing), or -1 when there is
        /// only scenery or nothing there: then the upright plane along the platform is used.
        /// </summary>
        public static int PickSurface(System.Collections.Generic.IReadOnlyList<AimHit> hits)
        {
            var best = -1;
            for (var i = 0; i < hits.Count; i++)
            {
                if (Math.Abs(hits[i].OffLane) > PlatformHalfDepth) continue;
                if (best < 0 || hits[i].Along < hits[best].Along) best = i;
            }
            return best;
        }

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
        // A shot along the slig's own lane leaves from the gun instead, so that whatever stands in the way is hit.
        public static ForegroundShot Shot(Vector3 muzzle, Vector3 target, float speed, bool startNearTarget)
        {
            var way = target - muzzle;
            var distance = way.Length();
            var direction = distance > 0f ? way / distance : Vector3.UnitX;
            var start = startNearTarget && distance > HitWindow ? target - direction * HitWindow : muzzle;
            return new ForegroundShot(start, direction * speed, FlightTime);
        }

        private static Vector3 Level(Vector3 v)
        {
            var level = new Vector3(v.X, 0f, v.Z);
            return level.LengthSquared() < 1e-6f ? Vector3.Zero : Vector3.Normalize(level);
        }
    }
}
