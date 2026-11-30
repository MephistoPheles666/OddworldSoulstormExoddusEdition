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

            // Most throws slip past the game's thin ray, so each stretch of flight is also checked by the mod.
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "HitDetectionV2"),
                prefix: new HarmonyMethod(typeof(FlyingMines), nameof(BeforeThrownObjectHitTest)));

            // Gunfire: the game's own bullet ray is not known to see mines, so each frame's flight is checked here.
            harmony.Patch(AccessTools.Method(typeof(global::Projectile), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(FlyingMines), nameof(BeforeBulletMove)),
                postfix: new HarmonyMethod(typeof(FlyingMines), nameof(AfterBulletMove)));
        }

        // A longer jump than this in one frame is not flight (the bullet went back to its pool).
        private const float LongestFlightPerFrame = 30f;

        private static void BeforeBulletMove(global::Projectile __instance, out Vector3? __state)
        {
            Vector3? from = null;
            Guard.Run(Feature, () => from = __instance.transform.position);
            __state = from;
        }

        private static void AfterBulletMove(global::Projectile __instance, Vector3? __state)
        {
            Guard.Run(Feature, () =>
            {
                if (__state == null) return;
                var from = __state.Value;
                var to = __instance.transform.position;
                var length = (to - from).magnitude;
                if (length <= 0f || length > LongestFlightPerFrame) return;

                var mine = MineSensor.FindHit(from, to, __instance.transform);
                if (mine != null) Detonate(mine, "shot");
            });
        }

        // The game calls this for every stretch of a thrown object's flight, just before its own thin ray test.
        private static void BeforeThrownObjectHitTest(global::ThrowablePickup __instance, Vector3 startPosition)
        {
            Guard.Run(Feature, () =>
            {
                var to = __instance.transform.position;
                if ((to - startPosition).magnitude > LongestFlightPerFrame) return;

                var mine = MineSensor.FindHit(startPosition, to, __instance.transform);
                if (mine != null) Detonate(mine, $"thrown {__instance.gameObject.name}");
            });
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
