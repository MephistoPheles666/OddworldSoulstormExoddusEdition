using System;
using System.Globalization;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// What is different for a slig that chanting took from another lane: it is watched from Abe's viewpoint, and it
    /// turns, aims and shoots where it stands, or walks within a physically verified static platform corridor.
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
        private static DistantSligWalk _walk;

        internal static global::PantsSlig Held => _held;

        internal static bool NativeLocomotion(global::Character character)
        {
            try { return IsHeld(character) && _walk != null && _walk.NativeLocomotion; }
            catch (Exception e) { _walk?.Fail(e.GetType().Name + ": " + e.Message); return false; }
        }

        public static void Install(Harmony harmony)
        {
            // The game's cinematic camera asks every frame who the player is and follows them (the possession ball
            // counts too), so the view can only be kept by not letting it update.
            harmony.Patch(AccessTools.Method(typeof(global::Oddworld.OddCineCamera), "OddLateUpdate"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeCameraUpdate)));
            // Pinning the body. The game moves a character in two steps inside DefaultMove: it advances the
            // character's place on its platform path, then moves the body (walking, turning steps, aiming, gravity).
            // Both are stopped for a gunner; a surveyed walker must pass both checks before either may advance.
            harmony.Patch(AccessTools.Method(typeof(global::Character), "DefaultMove"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeDefaultMove)),
                postfix: new HarmonyMethod(typeof(DistantSlig), nameof(AfterDefaultMove)),
                finalizer: new HarmonyMethod(typeof(DistantSlig), nameof(FinishDefaultMove)));
            harmony.Patch(AccessTools.Method(typeof(global::SplineRevival.PathController), "AddDistance"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforePathAdvance)));
            harmony.Patch(AccessTools.Method(typeof(global::Character), "Move"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeBodyMove)));
            // A stationary/aiming gunner still answers "no" to both direction questions.
            // Only a surveyed walker outside aim mode uses the native answers.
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
            _lastSeen = null;
            _walk = new DistantSligWalk(slig);
        }

        public static void Release(string why)
        {
            if (ReferenceEquals(_held, null)) return;
            var slig = _held;
            _held = null;
            _walk = null;
            DistantSligCamera.Restore();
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
                if (_held != null) DistantSligCamera.Follow(_held);
                else DistantSligCamera.Restore();
            });
            return update;
        }

        // Scoped to the exact character/path, restored even through nested movement or exceptions.
        private sealed class MoveContext
        {
            public global::Character Character;
            public global::SplineRevival.PathController Path;
            public float StartT;
            public bool Walking, Blocked;
        }
        private static MoveContext _moving;
        private const int StandingOnGround = 4;

        private static void BeforeDefaultMove(global::Character __instance, out MoveContext __state)
        {
            __state = _moving;
            _moving = null;
            var held = false;
            Guard.Run(Feature, () => held = IsHeld(__instance));
            if (!held) return;
            var context = new MoveContext { Character = __instance };
            _moving = context; // default is the proven pin, including a failed preparation
            Guard.Run(Feature, () =>
            {
                context.Path = __instance.m_PathController;
                context.StartT = context.Path == null ? 0f : context.Path.t;
                context.Walking = NativeLocomotion(__instance);
            });
        }
        private static void AfterDefaultMove(MoveContext __state) => _moving = __state;
        private static Exception FinishDefaultMove(Exception __exception, MoveContext __state)
        { _moving = __state; return __exception; }

        private static void BeforePathAdvance(global::SplineRevival.PathController __instance,
            ref float distance, bool allowForwardFlip, bool flattenDistance)
        {
            var context = _moving;
            if (context == null || context.Path != __instance) return;
            var held = false;
            Guard.Run(Feature, () => held = IsHeld(context.Character));
            if (!held) return;
            if (context.Walking && !context.Blocked && _walk != null
                && _walk.MayAdvance(distance, allowForwardFlip, flattenDistance)) return;
            context.Blocked = true;
            distance = 0f;
        }
        private static bool BeforeBodyMove(global::Character __instance, Vector3 __0, ref int __result)
        {
            var held = false;
            Guard.Run(Feature, () => held = IsHeld(__instance));
            if (!held) return true;
            var context = _moving;
            if (context != null && context.Character == __instance && context.Walking && !context.Blocked
                && _walk != null && _walk.MayMove(__0, context.StartT)) return true;
            // No body move has happened yet. Restore the path cursor too, rather than pulling a falling body back.
            if (context != null && context.Character == __instance && context.Walking && context.Path != null)
            {
                context.Blocked = true;
                Guard.Run(Feature, () => context.Path.SetPathT(context.StartT));
            }
            __result = StandingOnGround;
            return false;
        }

        private static void AfterAskedForDirection(global::ControllableCharacter __instance, ref bool __result)
        {
            var answer = __result;
            Guard.Run(Feature, () =>
            {
                if (answer && IsHeld(__instance) && !NativeLocomotion(__instance)) answer = false;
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
                _walk?.Tick();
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
