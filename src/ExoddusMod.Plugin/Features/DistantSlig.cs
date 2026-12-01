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
            // Pinning the body. The game moves a character in two steps inside DefaultMove: it advances the
            // character's place on its platform path, then moves the body (walking, turning steps, aiming, gravity).
            // Both are stopped; everything else in DefaultMove, turning to the path included, stays the game's own.
            harmony.Patch(AccessTools.Method(typeof(global::Character), "DefaultMove"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeDefaultMove)),
                postfix: new HarmonyMethod(typeof(DistantSlig), nameof(AfterDefaultMove)));
            harmony.Patch(AccessTools.Method(typeof(global::SplineRevival.PathController), "AddDistance"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforePathAdvance)));
            harmony.Patch(AccessTools.Method(typeof(global::Character), "Move"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeBodyMove)));
            // Gunner: to both of the game's questions about the movement keys the answer is "no" for the held slig, so
            // it never starts walking or turning by itself. Everything else it asks for (aim, fire, leaving) stays.
            harmony.Patch(AccessTools.Method(typeof(global::ControllableCharacter), "InputInFacingDirection"),
                postfix: new HarmonyMethod(typeof(DistantSlig), nameof(AfterAskedForDirection)));
            harmony.Patch(AccessTools.Method(typeof(global::ControllableCharacter), "InputInOppositeFacingDirection"),
                postfix: new HarmonyMethod(typeof(DistantSlig), nameof(AfterAskedForDirection)));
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

        // True while the game is inside the held slig's own movement update.
        private static bool _movingHeldSlig;

        // What the game's Move() reports for a body standing on something (CollisionFlags.Below). Its answer feeds
        // the ground check, so a pinned slig is never found to be in the air.
        private const int StandingOnGround = 4;

        private static void BeforeDefaultMove(global::Character __instance)
        {
            _movingHeldSlig = false;
            Guard.Run(Feature, () => _movingHeldSlig = IsHeld(__instance));
        }

        private static void AfterDefaultMove() => _movingHeldSlig = false;

        private static void BeforePathAdvance(ref float distance)
        {
            if (_movingHeldSlig) distance = 0f;
        }

        private static bool BeforeBodyMove(global::Character __instance, ref int __result)
        {
            var pinned = false;
            Guard.Run(Feature, () => pinned = IsHeld(__instance));
            if (!pinned) return true;
            __result = StandingOnGround;
            return false;
        }

        private static void AfterAskedForDirection(global::ControllableCharacter __instance, ref bool __result)
        {
            var answer = __result;
            Guard.Run(Feature, () =>
            {
                if (answer && IsHeld(__instance)) answer = false;
            });
            __result = answer;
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
                // Before the game's own update, so that its aiming already sees the side chosen for this frame.
                DistantSligAim.Face(__instance);
                // Nothing puts it back any more: the trace shows whether anything still gets past the pin.
                TraceMovement(__instance);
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
