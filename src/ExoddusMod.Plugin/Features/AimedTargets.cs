using System.Collections.Generic;
using ExoddusMod.Core;
using UnityEngine;
using NumericsVector = System.Numerics.Vector3;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>The characters, flying mines and zapper orbs in the scene, as things the gunner's crosshair can be on.</summary>
    internal static class AimedTargets
    {
        private const float ListAge = 0.5f;          // seconds the list of who is in the scene is kept
        private const float SlackPixels = 14f;       // at 1080 lines; the allowed miss on screen
        private const float FallbackHalfHeight = 0.9f;
        private const float FallbackRadius = 0.6f;

        private static readonly List<Component> Listed = new List<Component>();
        private static float _listedAt = -1f;

        /// <summary>The point to shoot at if the pointer is on a target, otherwise null.</summary>
        public static NumericsVector? Under(Camera camera, Ray ray, global::ShootingSlig shooter, out string name)
        {
            name = null;
            Refresh();

            var bodies = new List<AimBody>();
            var names = new List<string>();
            foreach (var target in Listed)
            {
                if (target == null || !target.gameObject.activeInHierarchy) continue;
                if (target.transform.IsChildOf(shooter.transform)) continue;
                var greeter = target.TryCast<global::Greeter>();
                if (greeter != null && ZapperOrbs.IsGone(greeter)) continue;
                bodies.Add(BodyOf(target));
                names.Add(target.gameObject.name);
            }

            foreach (var (orb, centre, radius) in ZapperOrbs.Standing())
            {
                bodies.Add(new AimBody(ToNumerics(centre), ToNumerics(centre), radius));
                names.Add(orb.gameObject.name);
            }

            var perUnit = 2f * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / 1080f;
            var picked = AimTargets.Pick(ToNumerics(ray.origin), ToNumerics(ray.direction), bodies, perUnit * SlackPixels);
            if (picked == null) return null;
            name = "target " + names[picked.Value.Index];
            return picked.Value.Point;
        }

        // Searching the whole scene is slow, so who is there is looked up twice a second; where they are, each time.
        private static void Refresh()
        {
            var now = Time.realtimeSinceStartup;
            if (_listedAt >= 0f && now - _listedAt < ListAge) return;
            _listedAt = now;
            Listed.Clear();
            foreach (var character in Object.FindObjectsOfType<global::Character>()) Listed.Add(character);
            foreach (var mine in Object.FindObjectsOfType<global::FlyingMine>()) Listed.Add(mine);
        }

        private static AimBody BodyOf(Component target)
        {
            var controller = target.GetComponent<CharacterController>();
            Collider collider = controller != null ? controller : target.GetComponent<Collider>();
            if (collider != null && collider.enabled)
            {
                var bounds = collider.bounds;
                var radius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z), 0.3f, 1.5f);
                var half = Mathf.Max(0f, bounds.extents.y - radius);
                return new AimBody(ToNumerics(bounds.center - Vector3.up * half),
                    ToNumerics(bounds.center + Vector3.up * half), radius);
            }

            var middle = target.transform.position + Vector3.up * FallbackHalfHeight;
            return new AimBody(ToNumerics(middle - Vector3.up * 0.5f), ToNumerics(middle + Vector3.up * 0.5f),
                FallbackRadius);
        }

        private static NumericsVector ToNumerics(Vector3 v) => new NumericsVector(v.x, v.y, v.z);
    }
}
