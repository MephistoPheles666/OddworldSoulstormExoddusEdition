using System.Collections.Generic;
using System.Linq;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// A smoke bomb that breaks in a mine's blast has its smoke blown away at once. While a blast is on, a smoke bomb
    /// near it is not allowed to break; it is let to break afterwards, where it lies, and smokes as it would anywhere.
    /// The bomb striking a mine itself sets the mine off, and is held the same way.
    /// </summary>
    internal static class SmokeKeeper
    {
        private const string Feature = "MinesExplodeOnAnyHit";
        private static readonly BlastWindow Blasts = new BlastWindow();
        private static readonly List<global::ThrowablePickup> Held = new List<global::ThrowablePickup>();

        public static void Install(Harmony harmony)
        {
            var hold = new HarmonyMethod(typeof(SmokeKeeper), nameof(BeforeBreaking));
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "HandleEnvironmentHitV2"), prefix: hold);
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "BreakFromImpact"), prefix: hold);
        }

        /// <summary>An explosion has happened here.</summary>
        public static void Record(Vector3 at) => Blasts.Record(ToNumerics(at), Time.time);

        /// <summary>A smoke bomb that bounced off a mine on its own is held as well.</summary>
        public static void Hold(global::ThrowablePickup bomb)
        {
            if (!Held.Contains(bomb)) Held.Add(bomb);
        }

        private static bool BeforeBreaking(global::ThrowablePickup __instance, Transform hitTransform)
        {
            var breaks = true;
            Guard.Run(Feature, () =>
            {
                if (!MineRules.ReleasesSmoke(__instance.ItemID.ToString())) return;

                // Striking a mine: the mine goes off, the bomb waits.
                var struck = hitTransform == null ? null : hitTransform.GetComponentInParent<global::Explosive>();
                if (struck != null && MineRules.MineKinds.Contains(struck.GetIl2CppType().Name))
                {
                    FlyingMines.Detonate(struck, "thrown " + __instance.gameObject.name);
                    Blasts.Record(ToNumerics(__instance.transform.position), Time.time);
                }
                if (!Blasts.Active(ToNumerics(__instance.transform.position), Time.time)) return;

                Hold(__instance);
                breaks = false;
            });
            return breaks;
        }

        /// <summary>Once a frame: a held bomb breaks when the blast is over.</summary>
        public static void Tick()
        {
            if (Held.Count == 0) return;
            Guard.Run(Feature, () =>
            {
                foreach (var bomb in Held.ToList())
                {
                    if (bomb == null || !bomb.gameObject.activeInHierarchy)
                    {
                        Held.Remove(bomb);
                        continue;
                    }
                    var at = bomb.transform.position;
                    if (Blasts.Active(ToNumerics(at), Time.time)) continue;

                    Held.Remove(bomb);
                    Probe.Note($"SMOKE {bomb.gameObject.name} let to break after the blast");
                    bomb.BreakFromImpact(bomb.transform, Vector3.zero, at, Vector3.up, false, false);
                }
            });
        }

        private static System.Numerics.Vector3 ToNumerics(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
    }
}
