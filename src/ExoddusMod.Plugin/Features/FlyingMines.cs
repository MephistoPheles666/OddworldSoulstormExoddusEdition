using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Flying mines go off the moment they are hit, and the mines lying on the ground go off when anything thrown
    /// strikes them, and shots, rockets, mortar rounds and flames of any kind set both off. Chain reactions keep the
    /// game's own delays.
    /// </summary>
    internal static class FlyingMines
    {
        private const string Feature = "MinesExplodeOnAnyHit";

        public static void Install(Harmony harmony)
        {
            // The game already notices that a thrown object struck a mine; it just does nothing about it.
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "HandleEnvironmentHitV2"),
                postfix: new HarmonyMethod(typeof(FlyingMines), nameof(AfterThrownObjectHit)));

            // Most throws slip past the game's thin ray, and the game only runs that test during part of a flight
            // (bouncing is left to Unity's physics), so the mod follows every moving object itself.
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "OddFixedUpdate"),
                prefix: new HarmonyMethod(typeof(FlyingMines), nameof(BeforeThrownObjectStep)));

            // Rockets, mortar rounds and flames: each is followed the same way, and sets a mine off where it touches one.
            harmony.Patch(AccessTools.Method(typeof(global::BazookaProjectile), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(FlyingMines), nameof(AfterRocketMove)));
            harmony.Patch(AccessTools.Method(typeof(global::MortarRound), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(FlyingMines), nameof(AfterMortarMove)));
            harmony.Patch(AccessTools.Method(typeof(global::BaseBlob), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(FlyingMines), nameof(AfterFlameMove)));

            MineFreezer.Install(harmony);
            SmokeKeeper.Install(harmony);

            // Gunfire: the game's own bullet ray is not known to see mines, so each frame's flight is checked here.
            harmony.Patch(AccessTools.Method(typeof(global::Projectile), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(FlyingMines), nameof(BeforeBulletMove)),
                postfix: new HarmonyMethod(typeof(FlyingMines), nameof(AfterBulletMove)));
        }

        // A longer jump than this in one frame is not flight (the bullet went back to its pool).
        private const float LongestFlightPerFrame = MineRules.LongestFlightPerFrame;

        private static readonly Dictionary<int, (Vector3 Position, float Time)> Flown =
            new Dictionary<int, (Vector3, float)>();

        private static void AfterRocketMove(global::BazookaProjectile __instance) => AfterFlight(__instance, "a rocket");

        private static void AfterMortarMove(global::MortarRound __instance) => AfterFlight(__instance, "a mortar round");

        private static void AfterFlameMove(global::BaseBlob __instance)
        {
            if (MineRules.FlameSetsOffMines(__instance.mType.ToString(), __instance.mIsOnFire)) AfterFlight(__instance, "flames");
        }

        // Whatever flies by, each frame's stretch of its flight is tried against the mines.
        private static void AfterFlight(Component flying, string cause)
        {
            Guard.Run(Feature, () =>
            {
                var id = flying.GetInstanceID();
                var to = flying.transform.position;
                var now = Time.time;
                var known = Flown.TryGetValue(id, out var last) && now - last.Time <= ForgetAfterSeconds;
                if (Flown.Count > 2000) Flown.Clear();
                Flown[id] = (to, now);
                if (!known) return;

                var length = (to - last.Position).magnitude;
                if (length < SmallestStep || length > LongestFlightPerFrame) return;
                var mine = MineSensor.FindHit(last.Position, to, flying.transform, out _, out _, groundMines: true);
                if (mine != null) Detonate(mine, cause);
            });
        }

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

                var mine = MineSensor.FindHit(from, to, __instance.transform, out _, out _, groundMines: true);
                if (mine != null) Detonate(mine, "shot");
            });
        }

        private const float SmallestStep = 0.02f;      // less than this per physics step: lying still
        private const float KeptSpeedAfterBounce = 0.5f;
        private const float ForgetAfterSeconds = 0.5f; // a longer gap: the pooled object has been reused
        private static readonly Dictionary<int, (Vector3 Position, float Time)> LastSeen =
            new Dictionary<int, (Vector3, float)>();

        // On a hit the object gets the game's own impact handling at the point of contact, so it breaks, sticks or
        // goes off there. What is still flying afterwards is bounced back, because a mine is nothing Unity's
        // physics would bounce it off.
        private static void BeforeThrownObjectStep(global::ThrowablePickup __instance)
        {
            Guard.Run(Feature, () =>
            {
                var id = __instance.GetInstanceID();
                var to = __instance.transform.position;
                var now = Time.time;
                var known = LastSeen.TryGetValue(id, out var last) && now - last.Time <= ForgetAfterSeconds;
                LastSeen[id] = (to, now);
                if (!known || __instance.IsEquippedInHand) return;

                var from = last.Position;
                var length = (to - from).magnitude;
                if (length < SmallestStep || length > LongestFlightPerFrame) return;

                var mine = MineSensor.FindHit(from, to, __instance.transform, out var impact, out var normal, groundMines: true);
                if (mine == null || !MineRules.ShouldDetonate(mine.IsEnabled, mine.m_bChainExplosionHappening)) return;

                var body = __instance.GetComponent<Rigidbody>();
                var arriving = body != null ? body.velocity : (to - from) / Time.fixedDeltaTime;
                Probe.Note(string.Format(CultureInfo.InvariantCulture,
                    "MINE contact {0}: thrown={1}, body={2}, speed={3:F1}", __instance.gameObject.name,
                    __instance.Thrown, body == null ? "none" : body.isKinematic ? "kinematic" : "dynamic",
                    arriving.magnitude));

                __instance.transform.position = impact;
                LastSeen[id] = (impact, now);
                // A smoke bomb broken here would have its smoke blown away by the blast: it bounces off and smokes
                // where it lands.
                var item = __instance.ItemID.ToString();
                if (!MineRules.ReleasesSmoke(item))
                {
                    __instance.HandleEnvironmentHitV2(mine.transform, impact, normal);
                    // A thrown explosive goes off with the mine it struck, not bounces away from the blast.
                    if (OrbRules.IsThrownExplosive(item) && __instance.gameObject.activeInHierarchy)
                    {
                        __instance.BreakFromImpact(mine.transform, arriving, impact, normal, false, false);
                        Probe.Note($"MINE {__instance.gameObject.name} set off with the mine it struck, still there: {__instance.gameObject.activeInHierarchy}");
                    }
                }
                else
                    SmokeKeeper.Hold(__instance, impact);
                Detonate(mine, $"thrown {__instance.gameObject.name}");   // in case the game's handler did not report it

                if (body != null && !body.isKinematic && __instance.gameObject.activeInHierarchy)
                {
                    var bounced = Bounce.Off(ToNumerics(arriving), ToNumerics(normal), KeptSpeedAfterBounce);
                    body.velocity = new Vector3(bounced.X, bounced.Y, bounced.Z);
                }
            });
        }

        private static System.Numerics.Vector3 ToNumerics(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        private static void AfterThrownObjectHit(Transform hitTransform)
        {
            Guard.Run(Feature, () =>
            {
                if (hitTransform == null) return;
                var mine = hitTransform.GetComponentInParent<global::Explosive>();
                if (mine != null && MineRules.MineKinds.Contains(mine.GetIl2CppType().Name)) Detonate(mine, "thrown object");
            });
        }

        internal static void GasBlast(Vector3 from, float radius)
        {
            Guard.Run(Feature, () =>
            {
                var mines = MineSensor.BlastTargets(from, radius);
                Probe.Note($"MINE brew cloud blast at {from}, radius={radius:F2}, targets={mines.Length}");
                foreach (var mine in mines)
                    if (mine != null) Detonate(mine, "a possessed brew cloud");
            });
        }

        private const float OnceWithin = 0.5f;           // seconds in which a mine goes off only once
        private static readonly Dictionary<int, float> LastBlew = new Dictionary<int, float>();
        private static float _nextFireLook;

        /// <summary>
        /// Open fire on the ground (burning brew, flames) sets a mine off when it burns under or beside it. The game
        /// keeps its fire in a grid of tiles, asked here a few times a second about the spots around each mine.
        /// </summary>
        public static void FireWatch()
        {
            if (Time.realtimeSinceStartup < _nextFireLook) return;
            _nextFireLook = Time.realtimeSinceStartup + 0.5f;
            Guard.Run(Feature, () =>
            {
                // Only mines near the picture matter, and the scene is searched once for all of them, not once each.
                var cam = Camera.main;
                var here = cam == null ? Vector3.zero : cam.transform.position;
                var near = MineSensor.GroundMines().Where(m => cam == null || (m.Centre - here).magnitude < NearTheView).ToList();
                if (near.Count == 0) return;
                var flames = FlamePlaces(near);
                foreach (var (mine, centre) in near)
                {
                    if (!flames.Any(spot => MineRules.FlamesReach((spot - centre).magnitude))) continue;
                    if (!MineRules.FireOnGroundSetsOff(true, !mine.IsEnabled)) continue;
                    Detonate(mine, "fire on the ground");
                }
            });
        }

        private const float NearTheView = 45f;
        private static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<ParticleSystem.Particle> FireParticles =
            new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<ParticleSystem.Particle>(256);

        // Only burning blobs and live visible world-flame particles count. Character/weapon effects are not ground fire.
        private static List<Vector3> FlamePlaces(List<(global::Explosive Mine, Vector3 Centre)> mines)
        {
            var places = new List<Vector3>();
            foreach (var blob in Object.FindObjectsOfType<global::BaseBlob>())
            {
                var type = blob.mType;
                if (blob.mIsOnFire || type == global::BaseBlob.BlobType.Fire || type == global::BaseBlob.BlobType.AbeFlameThrower)
                    places.Add(blob.transform.position);
            }
            foreach (var system in Object.FindObjectsOfType<ParticleSystem>())
            {
                var name = system.gameObject.name;
                if (!MineRules.IsFlameName(name)) continue;
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                if (!MineRules.IsLiveWorldFlame(system.isPlaying, system.particleCount,
                    renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy,
                    system.GetComponentInParent<global::Character>() != null)) continue;
                // The emitter can be offset from the visible fire. Test live particles, never its root transform.
                var bounds = renderer.bounds;
                if (!mines.Any(m => (bounds.ClosestPoint(m.Centre) - m.Centre).sqrMagnitude <= MineRules.FlameReach * MineRules.FlameReach)) continue;
                var count = system.GetParticles(FireParticles);
                for (var i = 0; i < count; i++)
                {
                    var particle = FireParticles[i];
                    if (particle.remainingLifetime <= 0f || particle.startColor.a == 0) continue;
                    // The legacy simulationSpace getter calls a missing MainModule member in this build.
                    // Resolve only positions consistent with the renderer's world bounds; ambiguous samples are ignored.
                    var world = particle.position;
                    var local = system.transform.TransformPoint(particle.position);
                    var isWorld = bounds.Contains(world);
                    var isLocal = bounds.Contains(local);
                    if (!isWorld && !isLocal) continue;
                    if (isWorld && isLocal && (world - local).sqrMagnitude > 0.0001f) continue;
                    var at = isWorld ? world : local;
                    foreach (var (mine, centre) in mines)
                    {
                        if (system.transform.IsChildOf(mine.transform) || !MineRules.FlamesReach((at - centre).magnitude)) continue;
                        places.Add(at);
                        if (Notes.ShouldLog("live-flame:" + name, Time.realtimeSinceStartup, out _))
                            Probe.Note($"MINE {mine.gameObject.name}: live world flame {name}, particle distance={(at - centre).magnitude:F2}");
                        break;
                    }
                }
            }
            return places;
        }

        private static readonly CallGate Notes = new CallGate(40, 1.0);
        internal static void Detonate(global::Explosive mine, string cause)
        {
            if (!MineRules.ShouldDetonate(mine.IsEnabled, mine.m_bChainExplosionHappening)) return;

            // The game's own sensing and the mod's can both see one and the same strike: once is enough.
            var id = mine.GetInstanceID();
            if (LastBlew.TryGetValue(id, out var before) && Time.time - before < OnceWithin) return;
            LastBlew[id] = Time.time;

            // What the game does when a mine's fuse runs out, without the fuse: the pending flag stays up during
            // the explosion so that the mine's own blast cannot set it off a second time.
            mine.m_bChainExplosionHappening = true;
            try { mine.Explode(new global::ExplosiveParams(mine.m_damage, true)); }
            finally { mine.m_bChainExplosionHappening = false; }
            Probe.Note($"MINE detonate {mine.gameObject.name} by {cause}");
        }
    }
}
