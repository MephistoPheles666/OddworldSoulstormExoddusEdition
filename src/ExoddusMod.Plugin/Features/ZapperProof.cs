using HarmonyLib;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// With the F7 invincibility on, zapper orbs and Greeters still notice and zap, with their lightning, flash and
    /// sound, but the zap does no harm: not to Abe, and not to the possession ball or the character it carries.
    /// The harm travels through a few calls the game makes while the zapper's own code runs; those are closed.
    /// </summary>
    internal static class ZapperProof
    {
        private const string Feature = "ZapperProof";

        // How many of the zappers' own routines are running right now; harm is refused while there is one.
        private static int _inside;

        // Only the player's own F7 counts: the game switches invincibility on by itself around some cutscenes,
        // where an orb may have a scripted part to play.
        internal static bool Protected => TestKeys.InvincibleByKey && global::Cheats.GodMode;

        /// <summary>Called every frame, in case a routine ended without its postfix running.</summary>
        public static void Reset() => _inside = 0;

        public static void Install(Harmony harmony)
        {
            var enter = new HarmonyMethod(typeof(ZapperProof), nameof(Enter));
            var leave = new HarmonyMethod(typeof(ZapperProof), nameof(Leave));
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "DoAlertZap"), prefix: enter, postfix: leave);
            harmony.Patch(AccessTools.Method(typeof(global::Chantelle), "DoAlertZap"), prefix: enter, postfix: leave);
            harmony.Patch(AccessTools.Method(typeof(global::ProximitySuppressor), "DoAlertZap"), prefix: enter, postfix: leave);
            harmony.Patch(AccessTools.Method(typeof(global::ProximitySuppressor), "OddUpdate"), prefix: enter, postfix: leave);
            harmony.Patch(AccessTools.Method(typeof(global::Greeter), "ZapCharacter"), prefix: enter, postfix: leave);

            var refuse = new HarmonyMethod(typeof(ZapperProof), nameof(RefuseHarm));
            harmony.Patch(AccessTools.Method(typeof(global::Messenger), "HandleMessage"), prefix: refuse);
            harmony.Patch(AccessTools.Method(typeof(global::Abe), "ReceiveDamage"), prefix: refuse);
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "ReceiveDamage"), prefix: refuse);
        }

        private static void Enter(out bool __state)
        {
            var entered = false;
            Guard.Run(Feature, () =>
            {
                if (!Protected) return;
                _inside++;
                entered = true;
            });
            __state = entered;
        }

        private static void Leave(bool __state)
        {
            if (__state && _inside > 0) _inside--;
        }

        private static bool RefuseHarm() => _inside == 0;
    }
}
