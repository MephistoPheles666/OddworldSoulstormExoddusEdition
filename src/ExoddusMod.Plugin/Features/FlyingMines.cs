using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>Flying mines go off when hit, using the game's own delayed chain explosion.</summary>
    internal static class FlyingMines
    {
        private const string Feature = "MinesExplodeOnAnyHit";

        public static void Install(Harmony harmony)
        {
            // The game already notices that a thrown object struck a mine; it just does nothing about it.
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "HandleEnvironmentHitV2"),
                postfix: new HarmonyMethod(typeof(FlyingMines), nameof(AfterThrownObjectHit)));
        }

        private static void AfterThrownObjectHit(Transform hitTransform)
        {
            Guard.Run(Feature, () =>
            {
                if (hitTransform == null) return;
                var mine = hitTransform.GetComponentInParent<global::FlyingMine>();
                if (mine != null) Detonate(mine, "thrown object");
            });
        }

        internal static void Detonate(global::FlyingMine mine, string cause)
        {
            if (!MineRules.ShouldDetonate(mine.IsEnabled, mine.m_bChainExplosionHappening)) return;
            mine.StartChainExplosion();
            Probe.Note($"MINE detonate {mine.gameObject.name} by {cause}");
        }
    }
}
