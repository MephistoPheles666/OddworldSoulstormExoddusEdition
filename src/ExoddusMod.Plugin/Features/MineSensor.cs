using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;
using ExoddusMod.Core;
using UnityEngine;
using NumericsVector = System.Numerics.Vector3;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// The mod's own hit test for flying mines. The game checks flights with a single thin ray, which mostly slips
    /// past a mine; here the flight only has to pass within the visible size of the model.
    /// </summary>
    internal static class MineSensor
    {
        private const float RefreshSeconds = 1f;
        private const float NearMissDistance = 3f;

        private sealed class Target
        {
            public global::Explosive Mine;
            public bool OnTheGround;
            public Renderer[] Models;
            public float Radius;
        }

        private static readonly List<Target> Targets = new List<Target>();
        private static readonly HashSet<int> Described = new HashSet<int>();
        private static readonly CallGate NearMisses = new CallGate(40, 1.0);
        private static float _nextRefresh;
        private static string _knownKinds;

        /// <summary>The mine this stretch of flight hits, or null; also where it first touches it.</summary>
        /// <param name="groundMines">Whether the mines lying on the ground count too (for thrown things, not shots).</param>
        public static global::Explosive FindHit(Vector3 from, Vector3 to, Transform flyingObject,
            out Vector3 impact, out Vector3 normal, bool groundMines = false)
        {
            impact = to;
            normal = Vector3.up;
            Refresh();
            foreach (var target in Targets)
            {
                // Unity's == also catches mines that have been destroyed with their level.
                if (target.Mine == null || !target.Mine.isActiveAndEnabled) continue;
                if (target.OnTheGround && !groundMines) continue;
                if (!TryCentre(target, out var centre)) continue;

                var reached = Sweep.Reaches(ToNumerics(from), ToNumerics(to), ToNumerics(centre), target.Radius,
                    out var closest, out var distance);
                if (!reached)
                {
                    if (distance <= NearMissDistance) NearMiss(target, flyingObject, distance, "passed by");
                    continue;
                }

                string blocker = null;
                foreach (var leg in Sweep.SightLegs(ToNumerics(from), closest, ToNumerics(centre)))
                {
                    blocker = Blocker(ToUnity(leg.From), ToUnity(leg.To), target.Mine.transform, flyingObject);
                    if (blocker != null) break;
                }
                if (blocker != null)
                {
                    NearMiss(target, flyingObject, distance, $"blocked by {blocker}");
                    continue;
                }
                impact = ToUnity(Sweep.EntryPoint(ToNumerics(from), ToNumerics(to), ToNumerics(centre), target.Radius));
                normal = (impact - centre).normalized;
                return target.Mine;
            }
            return null;
        }

        internal static global::Explosive[] BlastTargets(Vector3 from, float radius)
        {
            Refresh();
            var hits = new List<global::Explosive>();
            if (radius <= 0f) return hits.ToArray();
            foreach (var target in Targets.ToArray())
            {
                var mine = target.Mine;
                if (mine == null || !mine.isActiveAndEnabled || !MineRules.ShouldDetonate(mine.IsEnabled, mine.m_bChainExplosionHappening)) continue;
                TryCentre(target, out var centre);
                var contact = TryBounds(target.Models, out var bounds) ? bounds.ClosestPoint(from) : centre;
                if ((contact - from).sqrMagnitude > radius * radius) continue;
                if (Blocker(from, contact, mine.transform, null) != null) continue;
                hits.Add(mine);
            }
            return hits.ToArray();
        }

        // Something solid between the flight and the mine means no hit. Characters (the shooter) do not count.
        internal static string Blocker(Vector3 from, Vector3 to, Transform target, Transform flyingObject)
        {
            var step = to - from;
            var length = step.magnitude;
            if (length <= 0f) return null;

            var found = Physics.RaycastAll(from, step / length, length, ~0, QueryTriggerInteraction.Ignore);
            if (found == null) return null;
            for (var i = 0; i < found.Length; i++)
            {
                var collider = found[i].collider;
                if (collider.transform.IsChildOf(target)) continue;
                if (flyingObject != null && collider.transform.IsChildOf(flyingObject)) continue;
                if (collider.GetComponentInParent<global::Character>() != null) continue;
                var explosive = collider.GetComponentInParent<global::Explosive>();
                if (explosive != null && MineRules.MineKinds.Contains(explosive.GetIl2CppType().Name)) continue;
                if (collider.GetComponentInParent<global::ChantSuppressor>() != null) continue;
                if (collider.GetComponentInParent<global::MovementDetector>() != null) continue;
                var name = collider.gameObject.name;
                if (MineRules.IsNoWall(name)) continue;
                return name;
            }
            return null;
        }

        /// <summary>The mines lying on the ground, with where they are, for the fire watch.</summary>
        public static IEnumerable<(global::Explosive Mine, Vector3 Centre)> GroundMines()
        {
            Refresh();
            foreach (var target in Targets)
                if (target.OnTheGround && target.Mine != null && target.Mine.isActiveAndEnabled)
                {
                    TryCentre(target, out var centre);
                    yield return (target.Mine, centre);
                }
        }

        private static void Refresh()
        {
            if (Time.realtimeSinceStartup < _nextRefresh) return;
            _nextRefresh = Time.realtimeSinceStartup + RefreshSeconds;

            Targets.Clear();
            // Mines come in several kinds, all of them explosives: they are found by the kind's name.
            var mines = new List<(global::Explosive Mine, bool OnTheGround)>();
            var counts = new SortedDictionary<string, int>();
            foreach (var explosive in Object.FindObjectsOfType<global::Explosive>())
            {
                var kind = explosive.GetIl2CppType().Name;
                if (!MineRules.MineKinds.Contains(kind)) continue;
                mines.Add((explosive, MineRules.IsOnTheGround(kind)));
                counts[kind] = counts.TryGetValue(kind, out var n) ? n + 1 : 1;
            }
            var known = string.Join(", ", counts.Select(pair => $"{pair.Key} x{pair.Value}"));
            if (known != _knownKinds)
            {
                _knownKinds = known;
                Probe.Note($"MINE sensor knows: {(known.Length == 0 ? "no mines" : known)}");
            }
            foreach (var (mine, onTheGround) in mines)
            {
                var models = new List<Renderer>();
                foreach (var renderer in mine.GetComponentsInChildren<Renderer>())
                {
                    // Meshes only: particles, trails and laser lines would inflate the size.
                    if (renderer.TryCast<MeshRenderer>() != null || renderer.TryCast<SkinnedMeshRenderer>() != null)
                        models.Add(renderer);
                }

                var target = new Target { Mine = mine, OnTheGround = onTheGround, Models = models.ToArray() };
                var modelRadius = 0f;
                if (TryBounds(target.Models, out var bounds))
                {
                    var e = bounds.extents;
                    modelRadius = Mathf.Max(e.x, Mathf.Max(e.y, e.z));
                }
                target.Radius = MineRules.HitRadius(modelRadius);
                Targets.Add(target);
                // Twice at most: renderers are often off at first, and the real size is only measurable later.
                if (Described.Add(mine.GetInstanceID() * 2 + (modelRadius > 0f ? 1 : 0))) Describe(target, modelRadius);
            }
        }

        private static bool TryBounds(Renderer[] models, out Bounds bounds)
        {
            bounds = default;
            var any = false;
            foreach (var model in models)
            {
                if (model == null || !model.enabled) continue;
                if (!any) bounds = model.bounds;
                else bounds.Encapsulate(model.bounds);
                any = true;
            }
            return any;
        }

        private static bool TryCentre(Target target, out Vector3 centre)
        {
            centre = TryBounds(target.Models, out var bounds) ? bounds.center : target.Mine.transform.position;
            return true;
        }

        // One line per mine, so that the hit radius can be tuned from facts.
        private static void Describe(Target target, float modelRadius)
        {
            var text = new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture, "MINE geometry {0}: model radius {1:F2}, hit radius {2:F2}, models {3};",
                target.Mine.gameObject.name, modelRadius, target.Radius, target.Models.Length);
            var root = target.Mine.transform.position;
            TryCentre(target, out var centre);
            text.AppendFormat(CultureInfo.InvariantCulture, " centre offset {0:F2};", Vector3.Distance(root, centre));
            foreach (var collider in target.Mine.GetComponentsInChildren<Collider>())
            {
                var size = collider.bounds.size;
                text.AppendFormat(CultureInfo.InvariantCulture, " [{0} {1} layer={2} trigger={3} size={4:F2}x{5:F2}x{6:F2}]",
                    collider.GetIl2CppType().Name, collider.gameObject.name, collider.gameObject.layer,
                    collider.isTrigger, size.x, size.y, size.z);
            }
            Probe.Note(text.ToString());
        }

        private static void NearMiss(Target target, Transform flyingObject, float distance, string why)
        {
            var who = flyingObject == null ? "?" : flyingObject.gameObject.name;
            if (!NearMisses.ShouldLog(who + why, Time.realtimeSinceStartup, out _)) return;
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "MINE miss {0} vs {1}: {2} at {3:F2} (hit radius {4:F2})",
                who, target.Mine.gameObject.name, why, distance, target.Radius));
        }

        private static NumericsVector ToNumerics(Vector3 v) => new NumericsVector(v.x, v.y, v.z);

        private static Vector3 ToUnity(NumericsVector v) => new Vector3(v.X, v.Y, v.Z);
    }
}
