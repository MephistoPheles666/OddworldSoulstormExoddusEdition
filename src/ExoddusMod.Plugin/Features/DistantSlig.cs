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
        private const float StrayLimit = 1f;

        private static global::PantsSlig _held;
        private static Vector3 _anchor;
        private static int _unpossessedFrames;
        private static bool _cameraHeld;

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

        private static bool IsHeld(global::Character character)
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

                // Safety net for any other way of moving (aiming while moving, for one): never let it leave its spot.
                var strayed = Vector3.Distance(__instance.transform.position, _anchor);
                if (strayed > StrayLimit)
                {
                    Probe.Note(string.Format(CultureInfo.InvariantCulture, "POSSESS pulled back {0} from {1:F1} away (state={2})",
                        __instance.gameObject.name, strayed, __instance.State));
                    __instance.Teleport(_anchor, __instance.transform.rotation, true, false, true);
                }
            });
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
