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
                var step = __instance.transform.position - from;
                var length = step.magnitude;
                if (length <= 0f || length > LongestFlightPerFrame) return;

                // Triggers are ignored: a mine's large sensing zones must not count as a hit.
                var found = Physics.RaycastAll(from, step / length, length, ~0, QueryTriggerInteraction.Ignore);
                if (found == null || found.Length == 0) return;

                var hits = new PathHit[found.Length];
                var mines = new global::FlyingMine[found.Length];
                for (var i = 0; i < found.Length; i++)
                {
                    var collider = found[i].collider;
                    mines[i] = collider.GetComponentInParent<global::FlyingMine>();
                    var kind = mines[i] != null ? HitKind.Mine
                        : collider.GetComponentInParent<global::Character>() != null ? HitKind.Character
                        : HitKind.Solid;
                    hits[i] = new PathHit(found[i].distance, kind);
                }

                var index = ShotPath.FirstMine(hits);
                if (index >= 0) Detonate(mines[index], "shot");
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
