using BepInEx.Configuration;
using ExoddusMod.Core;
using UnityEngine;

namespace ExoddusMod.Plugin
{
    /// <summary>The switches the player flips during play. Kept in the config file, so they survive a restart.</summary>
    internal static class Toggles
    {
        private static ConfigEntry<bool> _oneTap;
        private static ConfigEntry<bool> _skipAny;
        private static ConfigEntry<bool> _hud;
        private static ConfigEntry<bool> _keepItems;

        public static bool OneTap => _oneTap?.Value ?? true;
        public static bool SkipAny => _skipAny?.Value ?? true;
        public static bool Hud => _hud?.Value ?? true;
        public static bool KeepItems => _keepItems?.Value ?? true;

        public static void Bind(ConfigFile config)
        {
            _oneTap = config.Bind("Switches", "OneTapActions", true, "F2: one tap instead of holding.");
            _skipAny = config.Bind("Switches", "SkipAnyCutscene", true, "F3: one tap of Space skips any cutscene.");
            _keepItems = config.Bind("Switches", "BigStacksAndKeptItems", true,
                "F5: up to 99 of an item, and Abe keeps what he carries from level to level.");
            _hud = config.Bind("Switches", "CheatListOnScreen", true, "F4: list the active cheats at the top of the screen.");
        }

        public static bool FlipOneTap() => Flip(_oneTap);
        public static bool FlipSkipAny() => Flip(_skipAny);
        public static bool FlipHud() => Flip(_hud);
        public static bool FlipKeepItems() => Flip(_keepItems);

        private static bool Flip(ConfigEntry<bool> entry)
        {
            if (entry == null) return true;
            entry.Value = !entry.Value;
            return entry.Value;
        }

        /// <summary>Everything the menus and the on-screen list need to know.</summary>
        public static ModStatus Status()
        {
            var invincible = false;
            try { invincible = global::Cheats.GodMode; }
            catch { /* not available yet while the game starts */ }
            return new ModStatus(TestKeys.CurrentSpeed, invincible, OneTap, SkipAny, Hud,
                ExoddusMod.Plugin.Features.ItemKeeper.Installed && KeepItems);
        }
    }
}
