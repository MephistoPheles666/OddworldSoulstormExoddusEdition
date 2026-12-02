using System.Collections.Generic;
using System.Globalization;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;
using NumericsVector = System.Numerics.Vector3;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// The gunner's aim. The game's own aim mode, trigger and gun are used; the mod decides which way the distant
    /// slig faces and sends each bullet to the spot under the mouse pointer: in the slig's own lane, or with the
    /// crouch key (S) held, at whoever or whatever the pointer is on at any depth, else on Abe's platform.
    /// </summary>
    internal static class DistantSligAim
    {
        private const string Feature = "AutoPossession";
        private static readonly CallGate Notes = new CallGate(30, 1.0);
        private static Vector3? _facing;
        private static int _facingSlig;

        private readonly struct Aim
        {
            public readonly NumericsVector Spot;
            public readonly bool AtNearPlatform;
            public readonly string On;

            public Aim(NumericsVector spot, bool atNearPlatform, string on)
            {
                Spot = spot;
                AtNearPlatform = atNearPlatform;
                On = on;
            }
        }

        public static void Install(Harmony harmony)
        {
            // The overload taking the slig is the outer one: it has set speed and spread by the time it returns.
            harmony.Patch(AccessTools.Method(typeof(global::Projectile), "Shoot", new[] { typeof(global::ShootingSlig) }),
                postfix: new HarmonyMethod(typeof(DistantSligAim), nameof(AfterSligBullet)));
            harmony.Patch(AccessTools.Method(typeof(global::PantsSlig), "PlayerAimMoveExecute"),
                prefix: new HarmonyMethod(typeof(DistantSligAim), nameof(BeforeAimStep)),
                postfix: new HarmonyMethod(typeof(DistantSligAim), nameof(AfterAimStep)));
        }

        /// <summary>Is the player aiming with this distant slig right now?</summary>
        internal static bool Aiming(global::ShootingSlig slig)
            => DistantSlig.IsHeld(slig) && Input.GetMouseButton(1);

        /// <summary>Turns the gunner. Runs late in the frame, after the game has posed it.</summary>
        internal static void Face(global::PantsSlig slig)
        {
            var camera = Camera.main;
            var abe = global::App.abe;
            if (camera == null || abe == null || Time.timeScale <= 0f) return;

            if (_facingSlig != slig.GetInstanceID())
            {
                _facingSlig = slig.GetInstanceID();
                _facing = null;
            }

            if (DistantSlig.NativeLocomotion(slig))
            {
                // Native locomotion owns facing while walking. Remember it for the next aimed shot.
                _facing = slig.transform.forward;
                return;
            }

            var normal = LaneNormal(abe, camera);
            var right = Gunner.ScreenRight(normal, ToNumerics(camera.transform.right));
            var aim = Aiming(slig) ? FindAim(camera, abe, slig, normal) : null;
            var wanted = Gunner.Facing(ToNumerics(slig.transform.position), aim?.Spot, aim?.AtNearPlatform ?? false, right,
                Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow),
                Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow),
                PointerAcross(camera, slig),
                _facing == null ? (NumericsVector?)null : ToNumerics(_facing.Value));
            if (wanted != null) _facing = ToUnity(wanted.Value);

            if (_facing == null) return;

            // Re-applied every frame: the game would otherwise turn it back to its own idea of the heading.
            slig.transform.rotation = Quaternion.LookRotation(_facing.Value, Vector3.up);
            AgreeOnFacing(slig, ToNumerics(_facing.Value));
        }

        // How far the pointer is to the right of the slig's middle on screen, as a share of the screen width.
        private static float PointerAcross(Camera camera, global::PantsSlig slig)
        {
            var body = slig.GetComponent<CharacterController>();
            var middle = body != null ? body.bounds.center : slig.transform.position + Vector3.up;
            return (Input.mousePosition.x - camera.WorldToScreenPoint(middle).x) / Screen.width;
        }

        // The game aims (and reads the movement keys) by its stored "along the platform path or against it" flag,
        // not by the body. Left behind, it keeps trying to turn the slig back: the aiming flickers.
        private static void AgreeOnFacing(global::PantsSlig slig, NumericsVector heading)
        {
            var path = slig.m_PathController;
            if (path == null) return;
            var along = Gunner.FacesAlongPath(heading, ToNumerics(path.GetFlatDirection(false)));   // false: unflipped
            if (path.forward == along) return;
            path.forward = along;
            if (Notes.ShouldLog("facing", Time.realtimeSinceStartup, out _))
                Probe.Note($"GUNNER facing flag set to forward={along} (state={slig.State})");
        }

        // The aiming step reads the sideways part of the aim input and turns the slig if it points to the other
        // side than the one the slig faces. For the held gunner it is given that part on the facing side, for the
        // length of the step only; the mod turns the gunner itself.
        private static void BeforeAimStep(global::PantsSlig __instance, out Vector2? __state)
        {
            Vector2? saved = null;
            Guard.Run(Feature, () =>
            {
                if (!DistantSlig.IsHeld(__instance) || !__instance.IsPossessed || DistantSlig.NativeLocomotion(__instance)) return;
                var aim = global::OddInput.Cached.Slig.Aim;
                var across = Gunner.AimAcrossThatKeepsFacing(aim.x, __instance.m_bFacingRight);
                if (across == aim.x) return;
                saved = aim;
                global::OddInput.Cached.Slig.Aim = new Vector2(across, aim.y);
                if (Notes.ShouldLog("turn", Time.realtimeSinceStartup, out _))
                    Probe.Note(string.Format(CultureInfo.InvariantCulture,
                        "GUNNER held back a turn: aim=({0:F2},{1:F2}) facingRight={2}", aim.x, aim.y,
                        __instance.m_bFacingRight));
            });
            __state = saved;
        }

        private static void AfterAimStep(Vector2? __state)
        {
            Guard.Run(Feature, () =>
            {
                if (__state != null) global::OddInput.Cached.Slig.Aim = __state.Value;
            });
        }

        private static void AfterSligBullet(global::Projectile __instance, global::ShootingSlig slig)
        {
            Guard.Run(Feature, () =>
            {
                if (!Aiming(slig)) return;

                var camera = Camera.main;
                var abe = global::App.abe;
                if (camera == null || abe == null) return;

                var aim = FindAim(camera, abe, slig, LaneNormal(abe, camera));
                if (aim == null) return;

                var muzzle = __instance.transform.position;
                var speed = __instance.velocity.magnitude;
                var shot = ForegroundAim.Shot(ToNumerics(muzzle), aim.Value.Spot, speed, aim.Value.AtNearPlatform);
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
                    var spot = aim.Value.Spot;
                    var mouse = Input.mousePosition;
                    Probe.Note(string.Format(CultureInfo.InvariantCulture,
                        "AIM {0} shot from ({1:F1},{2:F1},{3:F1}) to ({4:F1},{5:F1},{6:F1}) on {7}, speed {8:F0}, mouse ({9:F0},{10:F0}), state={11}",
                        aim.Value.AtNearPlatform ? "near-platform" : "sideways", muzzle.x, muzzle.y, muzzle.z,
                        spot.X, spot.Y, spot.Z, aim.Value.On, speed, mouse.x, mouse.y, slig.State));
                }
            });
        }

        private static NumericsVector LaneNormal(global::Abe abe, Camera camera)
            => ForegroundAim.LaneNormal(ToNumerics(abe.transform.forward), ToNumerics(camera.transform.forward));

        // The plane is Abe's platform with the crouch key held, otherwise the lane the slig itself stands in.
        private static Aim? FindAim(Camera camera, global::Abe abe, global::ShootingSlig slig, NumericsVector normal)
        {
            var near = ForegroundAim.Active(true, Input.GetKey(KeyCode.S), true);
            var lanePoint = near ? abe.transform.position : slig.transform.position;
            var ray = camera.ScreenPointToRay(Input.mousePosition);

            // With S, whatever the crosshair is on is the target, however near or far its platform is.
            if (near)
            {
                var target = AimedTargets.Under(camera, ray, slig, out var targetName);
                if (target != null) return new Aim(target.Value, true, targetName);
            }

            var surface = SurfaceUnderPointer(ray, lanePoint, ToUnity(normal), slig, out var on);
            if (surface != null) return new Aim(surface.Value, near, on);

            var plane = ForegroundAim.PointOnPlane(ToNumerics(ray.origin), ToNumerics(ray.direction),
                ToNumerics(lanePoint), normal);
            return plane == null ? (Aim?)null : new Aim(plane.Value, near, "the lane's plane");
        }

        // What the pointer really rests on: an edge of the platform, its middle, an enemy standing on it.
        private static NumericsVector? SurfaceUnderPointer(Ray ray, Vector3 lanePoint, Vector3 laneNormal,
            global::ShootingSlig shooter, out string on)
        {
            on = null;
            var found = Physics.RaycastAll(ray.origin, ray.direction, 600f, ~0, QueryTriggerInteraction.Ignore);
            if (found == null || found.Length == 0) return null;

            var hits = new List<AimHit>();
            var points = new List<(Vector3 Point, string Name)>();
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
