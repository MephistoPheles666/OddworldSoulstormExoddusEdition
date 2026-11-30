using System.Globalization;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;
using NumericsVector = System.Numerics.Vector3;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Shooting from the background onto Abe's platform. The game's own aiming and firing stay as they are; while
    /// the crouch key and the right button are held, each bullet the distant slig fires is sent to the spot under
    /// the mouse pointer on Abe's platform, and the mod draws its own crosshair there.
    /// </summary>
    internal static class DistantSligAim
    {
        private const string Feature = "AutoPossession";
        private static readonly CallGate Notes = new CallGate(15, 2.0);

        public static void Install(Harmony harmony)
        {
            // The overload taking the slig is the outer one: it has set speed and spread by the time it returns.
            harmony.Patch(AccessTools.Method(typeof(global::Projectile), "Shoot", new[] { typeof(global::ShootingSlig) }),
                postfix: new HarmonyMethod(typeof(DistantSligAim), nameof(AfterSligBullet)));
        }

        /// <summary>Is the player aiming at Abe's platform right now?</summary>
        internal static bool Aiming(global::ShootingSlig slig)
            => ForegroundAim.Active(DistantSlig.IsHeld(slig), Input.GetKey(KeyCode.S), Input.GetMouseButton(1));

        private static void AfterSligBullet(global::Projectile __instance, global::ShootingSlig slig)
        {
            Guard.Run(Feature, () =>
            {
                if (!Aiming(slig)) return;

                var camera = Camera.main;
                var abe = global::App.abe;
                if (camera == null || abe == null) return;

                var ray = camera.ScreenPointToRay(Input.mousePosition);
                var normal = ForegroundAim.LaneNormal(ToNumerics(abe.transform.forward), ToNumerics(camera.transform.forward));
                var spot = SurfaceUnderPointer(ray, abe.transform.position, ToUnity(normal), slig, out var on)
                    ?? ForegroundAim.PointOnPlane(ToNumerics(ray.origin), ToNumerics(ray.direction),
                        ToNumerics(abe.transform.position), normal);
                if (spot == null) return;

                var muzzle = __instance.transform.position;
                var speed = __instance.velocity.magnitude;
                var shot = ForegroundAim.Shot(ToNumerics(muzzle), spot.Value, speed);
                var start = ToUnity(shot.Start);
                var velocity = ToUnity(shot.Velocity);

                __instance.transform.position = start;
                __instance.previousPosition = start;   // the game tests the stretch from here for hits
                __instance.startingPos = start;
                __instance.velocity = velocity;
                __instance.transform.rotation = Quaternion.LookRotation(velocity.normalized);
                __instance.remainingLifeTime = Mathf.Max(__instance.remainingLifeTime, shot.LifeTime);

                if (Notes.ShouldLog("shot", Time.realtimeSinceStartup, out _))
                {
                    var mouse = Input.mousePosition;
                    Probe.Note(string.Format(CultureInfo.InvariantCulture,
                        "AIM foreground shot from ({0:F1},{1:F1},{2:F1}) to ({3:F1},{4:F1},{5:F1}), speed {6:F0}, plane normal ({7:F2},{8:F2},{9:F2}), Abe z {10:F1}, mouse ({11:F0},{12:F0}) of {13}x{14}, on {15}",
                        muzzle.x, muzzle.y, muzzle.z, spot.Value.X, spot.Value.Y, spot.Value.Z, speed,
                        normal.X, normal.Y, normal.Z, abe.transform.position.z, mouse.x, mouse.y, Screen.width, Screen.height, on));
                }
            });
        }

        // What the pointer really rests on: an edge of the platform, its middle, an enemy standing on it.
        private static NumericsVector? SurfaceUnderPointer(Ray ray, Vector3 lanePoint, Vector3 laneNormal,
            global::ShootingSlig shooter, out string on)
        {
            on = "the platform's plane";
            var found = Physics.RaycastAll(ray.origin, ray.direction, 600f, ~0, QueryTriggerInteraction.Ignore);
            if (found == null || found.Length == 0) return null;

            var hits = new System.Collections.Generic.List<AimHit>();
            var points = new System.Collections.Generic.List<(Vector3 Point, string Name)>();
            for (var i = 0; i < found.Length; i++)
            {
                var collider = found[i].collider;
                if (collider.transform.IsChildOf(shooter.transform)) continue;
                var point = found[i].point;
                hits.Add(new AimHit(found[i].distance, Vector3.Dot(point - lanePoint, laneNormal)));
                points.Add((point, collider.gameObject.name));
            }

            var picked = ForegroundAim.PickSurface(hits);
            if (picked < 0) return null;
            on = points[picked].Name;
            return ToNumerics(points[picked].Point);
        }

        private static NumericsVector ToNumerics(Vector3 v) => new NumericsVector(v.x, v.y, v.z);

        private static Vector3 ToUnity(NumericsVector v) => new Vector3(v.X, v.Y, v.Z);
    }
}
