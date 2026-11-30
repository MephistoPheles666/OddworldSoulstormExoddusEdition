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
    /// the mouse pointer at Abe's depth.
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

        private static void AfterSligBullet(global::Projectile __instance, global::ShootingSlig slig)
        {
            Guard.Run(Feature, () =>
            {
                if (!ForegroundAim.Active(DistantSlig.IsHeld(slig), Input.GetKey(KeyCode.S), Input.GetKey(KeyCode.X),
                        Input.GetMouseButton(1)))
                    return;

                var camera = Camera.main;
                var abe = global::App.abe;
                if (camera == null || abe == null) return;

                var ray = camera.ScreenPointToRay(Input.mousePosition);
                var spot = ForegroundAim.PointOnPlane(ToNumerics(ray.origin), ToNumerics(ray.direction),
                    ToNumerics(abe.transform.position), ToNumerics(camera.transform.forward));
                if (spot == null) return;

                var muzzle = __instance.transform.position;
                var speed = __instance.velocity.magnitude;
                var shot = ForegroundAim.Shot(ToNumerics(muzzle), spot.Value, speed);
                var velocity = new Vector3(shot.Velocity.X, shot.Velocity.Y, shot.Velocity.Z);

                __instance.velocity = velocity;
                __instance.transform.rotation = Quaternion.LookRotation(velocity.normalized);
                // What the game's own into-depth shots use: scenery is passed until the bullet is near its spot.
                __instance.minTravelDistance = shot.ClearDistance;
                __instance.remainingLifeTime = Mathf.Max(__instance.remainingLifeTime, shot.LifeTime);

                if (Notes.ShouldLog("shot", Time.realtimeSinceStartup, out _))
                {
                    Probe.Note(string.Format(CultureInfo.InvariantCulture,
                        "AIM foreground shot from ({0:F1},{1:F1},{2:F1}) to ({3:F1},{4:F1},{5:F1}), speed {6:F0}, clear {7:F1}",
                        muzzle.x, muzzle.y, muzzle.z, spot.Value.X, spot.Value.Y, spot.Value.Z, speed, shot.ClearDistance));
                }
            });
        }

        private static NumericsVector ToNumerics(Vector3 v) => new NumericsVector(v.x, v.y, v.z);
    }
}
