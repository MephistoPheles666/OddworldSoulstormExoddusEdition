using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// With the F5 switch on: stacks go up to 99, and Abe keeps what he carries. A level's start sets the backpack
    /// (it empties it and puts the level's own items in); what is short after that is handed back. What was carried
    /// when a level was finished is also written to a file of the mod's, in case the game is left before the next
    /// level starts. The game's own files are not touched; the bigger limit is set on the running game only.
    /// </summary>
    internal static class ItemKeeper
    {
        private const string Feature = "BigStacksAndKeptItems";
        private static readonly Dictionary<int, int> GamesLimit = new Dictionary<int, int>();
        private static string _carriedFile;
        private static float _nextLimits;

        public static bool Installed { get; private set; }

        public static void Install(Harmony harmony)
        {
            _carriedFile = Path.Combine(Path.GetDirectoryName(typeof(ItemKeeper).Assembly.Location) ?? "", "carried-items.txt");
            harmony.Patch(AccessTools.Method(typeof(global::Oddworld.Prototyping.InventorySetterTrigger), "UpdateInventory"),
                prefix: new HarmonyMethod(typeof(ItemKeeper), nameof(BeforeBackpackIsSet)),
                postfix: new HarmonyMethod(typeof(ItemKeeper), nameof(AfterBackpackIsSet)));
            harmony.Patch(AccessTools.Method(typeof(global::App), "SetCurrentLevelCompleted"),
                prefix: new HarmonyMethod(typeof(ItemKeeper), nameof(BeforeLevelCompleted)));
            harmony.Patch(AccessTools.Method(typeof(global::App), "NewGameResetSave"),
                prefix: new HarmonyMethod(typeof(ItemKeeper), nameof(BeforeNewGame)));
            Installed = true;
        }

        /// <summary>Keeps the stack limits as the switch says; called every frame.</summary>
        public static void Tick()
        {
            if (!Installed || Time.realtimeSinceStartup < _nextLimits) return;
            _nextLimits = Time.realtimeSinceStartup + 1f;
            Guard.Run(Feature, ApplyLimits);
        }

        private static void ApplyLimits()
        {
            var manager = global::InventoryManager.Instance;
            var definitions = manager == null ? null : manager.ItemDefinitions;
            if (definitions == null) return;

            var changed = new List<string>();
            foreach (var definition in definitions)
            {
                if (definition == null) continue;
                var key = definition.GetInstanceID();
                if (!GamesLimit.TryGetValue(key, out var games)) GamesLimit[key] = games = definition.maxNumberOfPickups;
                var wanted = Toggles.KeepItems
                    ? ItemRules.StackLimit(games, definition.isUniqueItem, definition.unlimitedInventory)
                    : games;
                if (definition.maxNumberOfPickups == wanted) continue;
                definition.maxNumberOfPickups = wanted;
                changed.Add($"{definition.itemID} {games}->{wanted}");
            }
            if (changed.Count > 0) Probe.Note($"ITEMS stack limits: {string.Join(", ", changed)}");
        }

        private static Dictionary<string, int> Backpack()
        {
            var items = new Dictionary<string, int>();
            var manager = global::InventoryManager.Instance;
            var definitions = manager == null ? null : manager.ItemDefinitions;
            if (definitions == null) return items;
            foreach (var definition in definitions)
            {
                if (definition == null) continue;
                var count = manager.GetPickUpNumber(definition.itemID);
                if (count > 0) items[definition.itemID.ToString()] = count;
            }
            return items;
        }

        private static void BeforeBackpackIsSet(out Dictionary<string, int> __state)
        {
            Dictionary<string, int> before = null;
            Guard.Run(Feature, () =>
            {
                if (!Toggles.KeepItems) return;
                before = Backpack();
                foreach (var carried in Carried())
                    before[carried.Key] = Math.Max(carried.Value, before.TryGetValue(carried.Key, out var now) ? now : 0);
            });
            __state = before;
        }

        private static void AfterBackpackIsSet(Dictionary<string, int> __state)
        {
            Guard.Run(Feature, () =>
            {
                if (__state == null || !Toggles.KeepItems) return;
                var manager = global::InventoryManager.Instance;
                ApplyLimits();     // before anything is handed back, or it would be cut down to the old limit

                var after = Backpack();
                var back = ItemRules.ToGiveBack(__state, name => after.TryGetValue(name, out var count) ? count : 0);
                foreach (var item in back)
                    manager.AddToInventory((global::ItemID)Enum.Parse(typeof(global::ItemID), item.Key), item.Value, true);
                Forget();          // handed over: from now on the game's own save has it
                if (back.Count > 0)
                    Probe.Note($"ITEMS kept through the level start: {string.Join(", ", back.Select(i => $"{i.Key} +{i.Value}"))}");
            });
        }

        private static void BeforeLevelCompleted()
        {
            Guard.Run(Feature, () =>
            {
                if (!Toggles.KeepItems) return;
                var items = Backpack();
                File.WriteAllText(_carriedFile, ItemRules.Write(items));
                Probe.Note($"ITEMS level finished carrying {items.Count} kinds");
            });
        }

        private static void BeforeNewGame()
        {
            Guard.Run(Feature, Forget);
        }

        private static IReadOnlyDictionary<string, int> Carried()
            => File.Exists(_carriedFile)
                ? ItemRules.Parse(File.ReadAllText(_carriedFile))
                : new Dictionary<string, int>();

        private static void Forget()
        {
            if (File.Exists(_carriedFile)) File.Delete(_carriedFile);
        }
    }
}
