using System.Collections.Generic;
using ExoddusMod.Core;
using TMPro;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>Rewords the texts of a tip window while one-tap actions are on, and puts them back when off.</summary>
    internal static class PromptWords
    {
        private const float LookEvery = 0.1f;

        private static readonly Dictionary<int, float> NextLook = new Dictionary<int, float>();
        // Per text: what the game wrote, and what the mod wrote over it.
        private static readonly Dictionary<int, (string Games, string Ours)> Changed =
            new Dictionary<int, (string, string)>();

        public static void Keep(Component window)
        {
            var id = window.GetInstanceID();
            var now = Time.realtimeSinceStartup;
            if (NextLook.TryGetValue(id, out var next) && now < next) return;
            NextLook[id] = now + LookEvery;

            foreach (var text in window.GetComponentsInChildren<TMP_Text>())
            {
                var key = text.GetInstanceID();
                var known = Changed.TryGetValue(key, out var record);
                if (!known && text.textInfo != null && text.textInfo.characterCount == 0) continue;   // not written yet

                string current;
                try { current = text.text; }
                catch (Il2CppInterop.Runtime.Il2CppException) { continue; }   // nothing put in it yet
                if (current == null) continue;
                var games = known && current == record.Ours ? record.Games : current;
                var wanted = Toggles.OneTap ? PromptWording.OneTap(games) : games;
                if (wanted == current) continue;

                text.text = wanted;
                Changed[key] = (games, wanted);
                Probe.Note($"PROMPT reworded on {text.gameObject.name}: {wanted}");
            }
        }
    }
}
