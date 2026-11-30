using System;
using ExoddusMod.Core;
using UnityEngine;

namespace ExoddusMod.Plugin
{
    /// <summary>
    /// Development helpers that call the game's own cheat functions. They change gameplay and the save.
    /// F6: all items. F7: invincibility on/off. F8 / F9: previous / next checkpoint. F10: game speed x1/x2/x5/x10.
    /// </summary>
    public class TestKeys : MonoBehaviour
    {
        private const int QuantityPerItem = 10;
        private static readonly GameSpeed Speed = new GameSpeed();

        public TestKeys(IntPtr pointer) : base(pointer) { }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F6)) Run("F6 give items", GiveItems);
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
