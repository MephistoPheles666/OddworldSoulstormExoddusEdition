using System.Globalization;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// What is different for a slig that chanting took from another lane: it is watched from Abe's viewpoint, and it
    /// turns, aims and shoots where it stands instead of walking off a platform that is only scenery around it.
    /// A slig reached by steering the ball is not touched.
    /// </summary>
    internal static class DistantSlig
    {
        private const string Feature = "AutoPossession";
        private const int UnpossessedFramesBeforeRelease = 30;

        private static global::PantsSlig _held;
        private static Vector3 _anchor;
        private static int _unpossessedFrames;
        private static bool _cameraHeld;
        private static string _lastSeen;

        internal static global::PantsSlig Held => _held;

        public static void Install(Harmony harmony)
        {
            // The game's cinematic camera asks every frame who the player is and follows them (the possession ball
            // counts too), so the view can only be kept by not letting it update.
            harmony.Patch(AccessTools.Method(typeof(global::Oddworld.OddCineCamera), "OddLateUpdate"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeCameraUpdate)));
            // The game's one question before a standing slig starts walking: "is the player pushing the way it faces?"
            // Pushing the other way is asked separately and still turns it around.
            harmony.Patch(AccessTools.Method(typeof(global::ControllableCharacter), "InputInFacingDirection"),
                postfix: new HarmonyMethod(typeof(DistantSlig), nameof(AfterAskedToWalk)));
            harmony.Patch(AccessTools.Method(typeof(global::PantsSlig), "EndPossession"),
                postfix: new HarmonyMethod(typeof(DistantSlig), nameof(AfterSligReleased)));
            harmony.Patch(AccessTools.Method(typeof(global::PantsSlig), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeSligUpdate)));
        }

        public static void Take(global::PantsSlig slig)
        {
            Release("another slig was taken");
            _held = slig;
            _anchor = slig.transform.position;
            _unpossessedFrames = 0;
        }

        public static void Release(string why)
        {
            if (ReferenceEquals(_held, null)) return;
            var slig = _held;
            _held = null;
            if (slig != null) Probe.Note($"POSSESS released {slig.gameObject.name}: {why}");
        }

        internal static bool IsHeld(global::Character character)
            => _held != null && character != null && character.GetInstanceID() == _held.GetInstanceID();

        private static bool BeforeCameraUpdate()
        {
            var update = true;
            Guard.Run(Feature, () =>
            {
                var hold = CameraHold.ShouldHold(_held != null, AutoPossession.Attempting, AutoPossession.FramesSinceBallRan);
                if (hold != _cameraHeld)
                {
                    _cameraHeld = hold;
                    Probe.Note(hold ? "POSSESS camera held on Abe's view" : "POSSESS camera follows the game again");
                }
                update = !hold;
            });
            return update;
        }

        private static void AfterAskedToWalk(global::ControllableCharacter __instance, ref bool __result)
        {
            var walk = __result;
            Guard.Run(Feature, () =>
            {
                if (walk && IsHeld(__instance)) walk = false;
            });
            __result = walk;
        }

        private static void BeforeSligUpdate(global::PantsSlig __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!IsHeld(__instance)) return;
                if (!__instance.IsPossessed)
                {
                    // Death or a reloaded checkpoint ends a possession without the usual call.
                    if (++_unpossessedFrames >= UnpossessedFramesBeforeRelease) Release("no longer possessed");
                    return;
                }
                _unpossessedFrames = 0;
                TraceMovement(__instance);

                // Safety net for any other way of moving (aiming while moving, for one): never let it leave its spot.
                var strayed = Vector3.Distance(__instance.transform.position, _anchor);
                if (StrayRule.ShouldPullBack(strayed, __instance.IsTurning))
                {
                    Probe.Note(string.Format(CultureInfo.InvariantCulture, "POSSESS pulled back {0} from {1:F1} away (state={2})",
                        __instance.gameObject.name, strayed, __instance.State));
                    __instance.Teleport(_anchor, __instance.transform.rotation, true, false, true);
                }
            });
        }

        // Diagnostic for the awkward turning: one line whenever the state, the heading or the keys change.
        private static void TraceMovement(global::PantsSlig slig)
        {
            var forward = slig.transform.forward;
            var position = slig.transform.position;
            var seen = string.Format(CultureInfo.InvariantCulture, "state={0} heading=({1:F0},{2:F0}) keys={3}{4}{5}",
                slig.State, forward.x, forward.z, Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? "L" : "",
                Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? "R" : "",
                Input.GetMouseButton(1) ? "M" : "");
            if (seen == _lastSeen) return;
            _lastSeen = seen;
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "DISTANT {0:F2} {1} off={2:F2} pos=({3:F2},{4:F2},{5:F2})",
                Time.realtimeSinceStartup, seen, Vector3.Distance(position, _anchor), position.x, position.y, position.z));
        }

        private static void AfterSligReleased(global::PantsSlig __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (IsHeld(__instance)) Release("possession ended");
            });
        }
    }
}
