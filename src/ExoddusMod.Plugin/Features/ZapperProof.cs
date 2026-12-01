using HarmonyLib;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// With the F7 invincibility on, zapper orbs notice nothing (no chant, no possession ball, no possessed
    /// character), their zap does nothing, and a Greeter cannot zap the player.
    /// </summary>
    internal static class ZapperProof
    {
        private const string Feature = "ZapperProof";

        // Only the player's own F7 counts: the game switches invincibility on by itself around some cutscenes,
        // where an orb may have a scripted part to play.
        private static bool Protected => TestKeys.InvincibleByKey && global::Cheats.GodMode;

        public static void Install(Harmony harmony)
        {
            // Each target is written out, so that the shared-code check can see it.
            var blind = new HarmonyMethod(typeof(ZapperProof), nameof(NoticeNothing));
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "GetCharacterChantingInRange"), postfix: blind);
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "GetPossessionOrbInRange"), postfix: blind);
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "GetPossessedCharacterInRange"), postfix: blind);

            var skip = new HarmonyMethod(typeof(ZapperProof), nameof(BeforeZap));
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "DoAlertZap"), prefix: skip);
            harmony.Patch(AccessTools.Method(typeof(global::Chantelle), "DoAlertZap"), prefix: skip);
            harmony.Patch(AccessTools.Method(typeof(global::ProximitySuppressor), "DoAlertZap"), prefix: skip);
            harmony.Patch(AccessTools.Method(typeof(global::Greeter), "ZapCharacter"),
                prefix: new HarmonyMethod(typeof(ZapperProof), nameof(BeforeGreeterZap)));
        }

        private static void NoticeNothing(ref bool __result)
        {
            var result = __result;
            Guard.Run(Feature, () =>
            {
                if (result && Protected) result = false;
            });
            __result = result;
        }

        private static bool BeforeZap()
        {
            var zap = true;
            Guard.Run(Feature, () => zap = !Protected);
            return zap;
        }

        private static bool BeforeGreeterZap(global::Character character)
        {
            var zap = true;
            Guard.Run(Feature, () =>
            {
                if (!Protected || character == null) return;
                var player = global::App.Player;
                var abe = global::App.abe;
                var isPlayers = (abe != null && character.GetInstanceID() == abe.GetInstanceID())
                    || (player != null && character.GetInstanceID() == player.GetInstanceID());
                zap = !isPlayers;
            });
            return zap;
        }
    }
}
