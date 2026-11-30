using HarmonyLib;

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
        private static bool _couldWalk;
        private static int _unpossessedFrames;

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::App), "SetPlayer"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeSetPlayer)));
            harmony.Patch(AccessTools.Method(typeof(global::PantsSlig), "EndPossession"),
                postfix: new HarmonyMethod(typeof(DistantSlig), nameof(AfterSligReleased)));
            harmony.Patch(AccessTools.Method(typeof(global::PantsSlig), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(DistantSlig), nameof(BeforeSligUpdate)));
        }

        /// <summary>Called before the game possesses it: the camera may be asked for during that very call.</summary>
        public static void Take(global::PantsSlig slig)
        {
            Release("another slig was taken");
            _held = slig;
            _couldWalk = slig.ApplySelfMotionDelta;
            _unpossessedFrames = 0;
        }

        /// <summary>Called once the game has possessed it.</summary>
        public static void HoldInPlace(global::PantsSlig slig)
        {
            if (IsHeld(slig)) slig.ApplySelfMotionDelta = false;
        }

        public static void Release(string why)
        {
            if (ReferenceEquals(_held, null)) return;
            var slig = _held;
            _held = null;
            if (slig == null) return;   // destroyed with its level
            slig.ApplySelfMotionDelta = _couldWalk;
            Probe.Note($"POSSESS released {slig.gameObject.name}: {why}");
        }

        private static bool IsHeld(global::PantsSlig slig)
            => _held != null && slig.GetInstanceID() == _held.GetInstanceID();

        // Control still passes to the slig; only its request for the camera is dropped.
        private static void BeforeSetPlayer(global::Character player, ref bool cameraFocus)
        {
            var focus = cameraFocus;
            Guard.Run(Feature, () =>
            {
                if (player == null || _held == null || player.GetInstanceID() != _held.GetInstanceID() || !focus) return;
                focus = false;
                Probe.Note($"POSSESS camera stays with Abe ({player.gameObject.name})");
            });
            cameraFocus = focus;
        }

        private static void BeforeSligUpdate(global::PantsSlig __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!IsHeld(__instance)) return;
                if (__instance.IsPossessed)
                {
                    _unpossessedFrames = 0;
                    __instance.ApplySelfMotionDelta = false;
                }
                else if (++_unpossessedFrames >= UnpossessedFramesBeforeRelease)
                {
                    Release("no longer possessed");   // death or a reloaded checkpoint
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
