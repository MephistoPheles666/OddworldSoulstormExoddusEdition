using System;
using ExoddusMod.Core;
using UnityEngine;

namespace ExoddusMod.Plugin
{
    /// <summary>
    /// Development helpers that call the game's own cheat functions. They change gameplay and the save.
    /// F6: all items. F7: invincibility on/off, zapper orbs included. F8 / F9: previous / next checkpoint. F10: game speed x1/x2/x5/x10.
    /// F2 / F3 / F4 / F5 are the mod's own switches (one-tap actions, skip any cutscene, on-screen cheat list,
    /// 99 per stack with items kept between levels).
    /// </summary>
    public class TestKeys : MonoBehaviour
    {
        private const int QuantityPerItem = 10;
        private static readonly GameSpeed Speed = new GameSpeed();

        internal static float CurrentSpeed => Speed.Multiplier;

        /// <summary>The player switched invincibility on with F7 (the game also switches it on by itself).</summary>
        internal static bool InvincibleByKey { get; private set; }

        public TestKeys(IntPtr pointer) : base(pointer) { }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2)) Run("F2 one-tap actions", () => Probe.Note($"SWITCH one-tap actions: {Toggles.FlipOneTap()}"));
            else if (Input.GetKeyDown(KeyCode.F3)) Run("F3 skip any cutscene", () => Probe.Note($"SWITCH skip any cutscene: {Toggles.FlipSkipAny()}"));
            else if (Input.GetKeyDown(KeyCode.F4)) Run("F4 cheat list", () => Probe.Note($"SWITCH cheat list on screen: {Toggles.FlipHud()}"));
            else if (Input.GetKeyDown(KeyCode.F5)) Run("F5 big stacks, kept items", () => Probe.Note($"SWITCH big stacks and kept items: {Toggles.FlipKeepItems()}"));
            else if (Input.GetKeyDown(KeyCode.F6)) Run("F6 give items", GiveItems);
            else if (Input.GetKeyDown(KeyCode.F7)) Run("F7 invincibility", ToggleGodMode);
            else if (Input.GetKeyDown(KeyCode.F8)) Run("F8 previous checkpoint", () => global::Cheats.PreviousCheckpoint());
            else if (Input.GetKeyDown(KeyCode.F9)) Run("F9 next checkpoint", () => global::Cheats.NextCheckpoint());
            else if (Input.GetKeyDown(KeyCode.F10)) Run("F10 game speed", () => Probe.Note($"TESTKEY game speed is now x{Speed.Next()}"));

            // Applied every frame because the game resets the time scale itself (after a pause, for example).
            var scale = Speed.ValueToApply(Time.timeScale);
            if (scale.HasValue) Time.timeScale = scale.Value;
        }

        private static void Run(string label, Action action)
        {
            Probe.Note($"TESTKEY {label}");
            try { action(); }
            catch (Exception e) { Probe.Note($"TESTKEY {label} failed: {e.GetType().Name}: {e.Message}"); }
        }

        private static void ToggleGodMode()
        {
            global::Cheats.GodMode = !global::Cheats.GodMode;
            InvincibleByKey = global::Cheats.GodMode;
            Probe.Note($"TESTKEY invincibility is now {(global::Cheats.GodMode ? "ON" : "OFF")}");
        }

        private static void GiveItems()
        {
            var given = 0;
            var failed = 0;
            foreach (var name in TestItems.Select(Enum.GetNames(typeof(global::ItemID))))
            {
                try
                {
                    var id = (global::ItemID)Enum.Parse(typeof(global::ItemID), name);
                    global::Cheats.RobustAddItemToInventory(id, QuantityPerItem, false);
                    given++;
                }
                catch (Exception e)
                {
                    failed++;
                    Probe.Note($"TESTKEY item {name} failed: {e.GetType().Name}: {e.Message}");
                }
            }
            Probe.Note($"TESTKEY items requested: {given}, failed: {failed}");
        }
    }
}
