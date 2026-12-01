using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;
using NumericsVector = System.Numerics.Vector3;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Zapper orbs can be destroyed: by thrown explosives (each kind a number of times), by any other explosion, by
    /// two magazines of gunfire, and by three seconds of flamethrower. Other thrown things bounce off or break on them. The game can
    /// blow an orb up but never notices it being hit, so the mod does the noticing. A Greeter's own field is left
    /// alone.
    /// </summary>
    internal static class ZapperOrbs
    {
        private const string Feature = "ZapperOrbsDestructible";
        private const float LongestFlightPerFrame = 30f;
        private const float SmallestStep = 0.02f;
        private const float ForgetAfterSeconds = 0.5f;   // a longer gap: the pooled object has been reused
        private const float SameContact = 1.5f;          // one throw counts once
        private const float BreaksWithin = 3f;           // seconds an explosive gets to go off after striking
        private const float FuseWithin = 40f;            // the same for the sticky one, which waits first
        private const float FlameReach = 0.6f;           // beyond the size of the orb
        private const float KeptSpeedAfterBounce = 0.5f;
        private const float DefaultBlastRadius = 3f;
        private const float MountedReach = 2.5f;         // a scanner this close to an orb sits on it
        private const float LargestOrbPart = 2f;         // a bigger mesh (a light cone, a rail) says nothing of its size
        private const float SmallestOrbRadius = 0.9f;
        private const float NearMissDistance = 3f;
        private const float BlastLasts = 6f;

        private sealed class Orb
        {
            public global::ChantSuppressor It;
            public Transform Whole;     // everything that belongs to this orb: the script can sit on a part of it
            public readonly List<GameObject> SwitchedOff = new List<GameObject>();     // its scanners
            public readonly List<Light> HiddenLights = new List<Light>();
            public Renderer[] Models;
            public float Radius;
            public OrbDamage Damage = new OrbDamage();
            public readonly FlameClock Flame = new FlameClock();
            public bool Destroyed;
            public bool DestroyedAtCheckpoint;
            public float StruckAt = float.NegativeInfinity;   // by something thrown
            public GameObject Fire;
            public readonly List<Renderer> HiddenModels = new List<Renderer>();
            public readonly List<Collider> HiddenColliders = new List<Collider>();
        }

        private sealed class Thrown
        {
            public Orb Orb;
            public global::ThrowablePickup Pickup;
            public string Item;
            public float GiveUpAt;
        }

        private static readonly Dictionary<int, Orb> Orbs = new Dictionary<int, Orb>();
        private static readonly List<Thrown> OnTheirWay = new List<Thrown>();   // struck, not yet gone off
        private static readonly Dictionary<long, float> Contacts = new Dictionary<long, float>();
        private static readonly Dictionary<int, (Vector3 Position, float Time)> Pickups =
            new Dictionary<int, (Vector3, float)>();
        private static readonly Dictionary<int, (Vector3 Position, float Time)> Drops =
            new Dictionary<int, (Vector3, float)>();
        private static readonly CallGate Notes = new CallGate(40, 1.0);
        private static float _nextRefresh;
        // One bullet counts once for one orb, however many frames it takes to fly through.
        private static readonly Dictionary<long, float> Bullets = new Dictionary<long, float>();
        private static readonly HashSet<int> LeftAlone = new HashSet<int>();

        public static bool Installed { get; private set; }

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "OddFixedUpdate"),
                prefix: new HarmonyMethod(typeof(ZapperOrbs), nameof(BeforeThrownStep)));
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "HandleEnvironmentHitV2"),
                postfix: new HarmonyMethod(typeof(ZapperOrbs), nameof(AfterThrownHit)));
            var instead = new HarmonyMethod(typeof(ZapperOrbs), nameof(BeforeGameBreaks));
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "HandleEnvironmentHitV2"), prefix: instead);
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "BreakFromImpact"), prefix: instead);
            harmony.Patch(AccessTools.Method(typeof(global::BottlePickup), "BreakFromImpact"), prefix: instead);
            harmony.Patch(AccessTools.Method(typeof(global::Projectile), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(ZapperOrbs), nameof(BeforeBulletMove)),
                postfix: new HarmonyMethod(typeof(ZapperOrbs), nameof(AfterBulletMove)));
            harmony.Patch(AccessTools.Method(typeof(global::BaseBlob), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(ZapperOrbs), nameof(AfterBlobMove)));
            harmony.Patch(AccessTools.Method(typeof(global::Explosive), "Explode"),
                postfix: new HarmonyMethod(typeof(ZapperOrbs), nameof(AfterExplosive)));

            // A destroyed orb notices nothing and zaps nobody, whatever else of it the game keeps running.
            var blind = new HarmonyMethod(typeof(ZapperOrbs), nameof(DestroyedSeesNothing));
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "GetCharacterChantingInRange"), postfix: blind);
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "GetPossessionOrbInRange"), postfix: blind);
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "GetPossessedCharacterInRange"), postfix: blind);
            var harmless = new HarmonyMethod(typeof(ZapperOrbs), nameof(DestroyedZapsNobody));
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "DoAlertZap"), prefix: harmless);
            harmony.Patch(AccessTools.Method(typeof(global::Chantelle), "DoAlertZap"), prefix: harmless);
            harmony.Patch(AccessTools.Method(typeof(global::ProximitySuppressor), "DoAlertZap"), prefix: harmless);

            // Checkpoints: what was destroyed after the last one comes back with it.
            var saved = new HarmonyMethod(typeof(ZapperOrbs), nameof(AtCheckpoint));
            // (Not OnBeforeSave: Chantelle's is an empty body shared with thousands of other methods.)
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "StoreState"), postfix: saved);
            harmony.Patch(AccessTools.Method(typeof(global::Chantelle), "StoreState"), postfix: saved);
            harmony.Patch(AccessTools.Method(typeof(global::ProximitySuppressor), "StoreState"), postfix: saved);
            var restored = new HarmonyMethod(typeof(ZapperOrbs), nameof(AfterRestore));
            harmony.Patch(AccessTools.Method(typeof(global::ChantSuppressor), "RestoreState"), postfix: restored);
            harmony.Patch(AccessTools.Method(typeof(global::Chantelle), "RestoreState"), postfix: restored);
            harmony.Patch(AccessTools.Method(typeof(global::ProximitySuppressor), "RestoreState"), postfix: restored);
            Installed = true;
        }

        /// <summary>Once a frame: explosives that have gone off, and flames.</summary>
        public static void Tick()
        {
            if (!Installed) return;
            Guard.Run(Feature, () =>
            {
                var now = Time.time;
                for (var i = OnTheirWay.Count - 1; i >= 0; i--)
                {
                    var thrown = OnTheirWay[i];
                    var gone = thrown.Pickup == null || !thrown.Pickup.gameObject.activeInHierarchy;
                    if (!gone && now < thrown.GiveUpAt) continue;
                    OnTheirWay.RemoveAt(i);
                    if (gone) Harm(thrown.Orb, OrbRules.ShareOf(thrown.Item), thrown.Item);
                    else Probe.Note($"ORB {Name(thrown.Orb)}: {thrown.Item} never went off, not counted");
                }

                foreach (var orb in Orbs.Values)
                    if (orb.It != null && orb.Fire != null) orb.Fire.transform.position = Centre(orb);

                foreach (var orb in Orbs.Values.ToList())
                    if (orb.It != null && !orb.Destroyed && orb.Flame.IsBurningAt(now))
                        Harm(orb, OrbRules.FlameShare(Time.deltaTime), "flames");
            });
        }

        /// <summary>The orbs that can still be destroyed, with where they are, for the gunner's crosshair.</summary>
        public static IEnumerable<(Component Orb, Vector3 Centre, float Radius)> Standing()
        {
            if (!Installed) yield break;
            Refresh();
            foreach (var orb in Orbs.Values.ToList())
                if (orb.It != null && !orb.Destroyed && orb.It.isActiveAndEnabled)
                    yield return (orb.It, Centre(orb), orb.Radius);
        }

        // ---- thrown things ----------------------------------------------------------------------------------

        private static void BeforeThrownStep(global::ThrowablePickup __instance)
        {
            Guard.Run(Feature, () =>
            {
                var from = Step(Pickups, __instance.GetInstanceID(), __instance.transform.position);
                if (from == null || __instance.IsEquippedInHand || __instance.hasStuckToObject) return;
                var to = __instance.transform.position;
                var orb = FindHit(from.Value, to, __instance.transform, 0f, out var impact, out var normal, __instance.gameObject.name);
                if (orb == null || !FirstContact(__instance, orb)) return;

                var body = __instance.GetComponent<Rigidbody>();
                var arriving = body != null ? body.velocity : (to - from.Value) / Time.fixedDeltaTime;
                Strike(orb, __instance, impact, normal, arriving, body);
            });
        }

        // The game itself noticed the throw striking something that belongs to an orb.
        private static void AfterThrownHit(global::ThrowablePickup __instance, Transform hitTransform)
        {
            Guard.Run(Feature, () =>
            {
                if (hitTransform == null) return;
                var orb = OrbWith(hitTransform);
                if (orb == null || orb.Destroyed || !FirstContact(__instance, orb)) return;
                Count(orb, __instance, __instance.ItemID.ToString());
            });
        }

        private static bool FirstContact(global::ThrowablePickup pickup, Orb orb)
        {
            var key = ((long)pickup.GetInstanceID() << 32) ^ (uint)orb.It.GetInstanceID();
            var now = Time.time;
            if (Contacts.TryGetValue(key, out var last) && now - last < SameContact) return false;
            Contacts[key] = now;
            return true;
        }

        private static void Strike(Orb orb, global::ThrowablePickup pickup, Vector3 impact, Vector3 normal,
            Vector3 arriving, Rigidbody body)
        {
            var item = pickup.ItemID.ToString();
            pickup.transform.position = impact;
            Pickups[pickup.GetInstanceID()] = (impact, Time.time);
            if (OrbRules.SetsItOnFire(item))
            {
                Swallow(orb, pickup, item, impact);
                return;
            }
            Count(orb, pickup, item);

            var struck = MovingPart(orb);
            if (item == "StickyFizzyPow")
            {
                pickup.StickTo(struck, impact);
                return;
            }

            pickup.HandleEnvironmentHitV2(struck, impact, normal);
            if (!pickup.gameObject.activeInHierarchy) return;
            if (OrbRules.BreaksOnIt(item))
            {
                pickup.BreakFromImpact(struck, arriving, impact, normal, false, false);
                Probe.Note($"ORB {Name(orb)}: {item} did not break by itself; broken by the mod, still there: {pickup.gameObject.activeInHierarchy}");
            }
            if (body != null && !body.isKinematic && pickup.gameObject.activeInHierarchy)
            {
                var bounced = Bounce.Off(ToNumerics(arriving), ToNumerics(normal), KeptSpeedAfterBounce);
                body.velocity = new Vector3(bounced.X, bounced.Y, bounced.Z);
            }
        }

        // An explosive counts when it is gone, that is, when it has gone off.
        private static void Count(Orb orb, global::ThrowablePickup pickup, string item)
        {
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB {0} struck by {1} (harm so far {2:F2})",
                Name(orb), item, orb.Damage.Total));
            orb.StruckAt = Time.time;
            if (!OrbRules.IsThrownExplosive(item)) return;
            OnTheirWay.Add(new Thrown
            {
                Orb = orb,
                Pickup = pickup,
                Item = item,
                GiveUpAt = Time.time + (item == "StickyFizzyPow" ? FuseWithin : BreaksWithin),
            });
        }

        // A brewnade that broke on the orb the game's way would spill burning brew onto whoever is below. So on an
        // orb it is taken out of the world instead: its burst is shown, the orb catches fire, and nothing falls.
        private static void Swallow(Orb orb, global::ThrowablePickup pickup, string item, Vector3 at)
        {
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB {0} struck by {1} (harm so far {2:F2})",
                Name(orb), item, orb.Damage.Total));
            orb.StruckAt = Time.time;
            var burst = EffectCopy.Make(pickup.spawnPrefabOnBreak, at, false, "brewnade burst");
            if (burst != null) Object.Destroy(burst, BlastLasts);
            pickup.RemoveFromGameWorld();
            SetOnFire(orb);
            Harm(orb, OrbRules.ShareOf(item), item);
        }

        // The game's own collision can reach a brewnade first; then its handling is replaced.
        private static bool BeforeGameBreaks(global::ThrowablePickup __instance, Transform hitTransform)
        {
            var theGames = true;
            Guard.Run(Feature, () =>
            {
                if (hitTransform == null || !OrbRules.SetsItOnFire(__instance.ItemID.ToString())) return;
                var orb = OrbWith(hitTransform);
                if (orb == null || orb.Destroyed) return;
                theGames = false;
                if (FirstContact(__instance, orb))
                    Swallow(orb, __instance, __instance.ItemID.ToString(), __instance.transform.position);
            });
            return theGames;
        }

        // ---- bullets, flames, other blasts ------------------------------------------------------------------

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
                var orb = FindHit(from, to, __instance.transform, 0f, out _, out _);
                if (orb == null) return;

                var key = ((long)__instance.GetInstanceID() << 32) ^ (uint)orb.It.GetInstanceID();
                var now = Time.time;
                var counted = Bullets.TryGetValue(key, out var last) && now - last < SameContact;
                Bullets[key] = now;
                if (!counted) Harm(orb, OrbRules.ShotShare(MagazineOf(__instance)), "gunfire");
            });
        }

        // The magazine of the gun the bullet came from, if a slig fired it.
        private static int MagazineOf(global::Projectile bullet)
        {
            var shooter = bullet.sligOwner;
            var gun = shooter == null ? null : shooter.equippedGun;
            var clip = gun == null ? null : gun.clipSettings;
            var size = clip == null ? 0 : clip.shotsPerReload;
            if (Notes.ShouldLog($"magazine:{size}", Time.realtimeSinceStartup, out _))
                Probe.Note($"ORB gunfire from a magazine of {size} ({(shooter == null ? "no slig" : shooter.gameObject.name)})");
            return size;
        }

        private static void AfterBlobMove(global::BaseBlob __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (__instance.mType != global::BaseBlob.BlobType.AbeFlameThrower) return;
                var to = __instance.transform.position;
                var from = Step(Drops, __instance.GetInstanceID(), to) ?? to;
                if ((to - from).magnitude > LongestFlightPerFrame) from = to;
                var orb = FindHit(from, to, __instance.transform, FlameReach, out _, out _);
                if (orb != null) orb.Flame.DropArrived(Time.time);
            });
        }

        // Mines and barrels. (Thrown explosives are counted where they strike; orbs do not set each other off.)
        private static void AfterExplosive(global::Explosive __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (__instance.TryCast<global::ChantSuppressor>() != null) return;
                var radius = DefaultBlastRadius;
                var effect = __instance.m_cExplosionEffectInstance;
                var blast = effect == null ? null : effect.GetComponent<global::Explosion>();
                if (blast != null && blast.radius > 0f) radius = blast.radius;

                var from = __instance.CentrePoint;
                Refresh();
                foreach (var orb in Orbs.Values.ToList())
                {
                    if (orb.It == null || orb.Destroyed || !orb.It.isActiveAndEnabled) continue;
                    // Should a thrown explosive show up here too, it must not count as a blast of its own: it
                    // would then destroy the orb at once.
                    if (Time.time - orb.StruckAt < SameContact || OnTheirWay.Any(thrown => thrown.Orb == orb)) continue;
                    if (Vector3.Distance(from, Centre(orb)) <= radius + orb.Radius)
                        Harm(orb, OrbRules.BlastShare, $"the blast of {__instance.gameObject.name}");
                }
            });
        }

        // ---- harm and destruction ----------------------------------------------------------------------------

        private static void Harm(Orb orb, float share, string by)
        {
            if (orb.It == null || orb.Destroyed) return;
            var destroys = orb.Damage.Add(share);
            if (Notes.ShouldLog($"harm:{orb.It.GetInstanceID()}:{by}", Time.realtimeSinceStartup, out _))
                Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB {0} harmed by {1}: {2:F2} of 1", Name(orb),
                    by, orb.Damage.Total));
            if (!destroys) return;

            orb.Destroyed = true;
            Probe.Note($"ORB {Name(orb)} destroyed by {by}");
            PutOutFire(orb);
            // The game's own blast, as its damage routine would set it off. It does not remove the orb by itself.
            var where = Centre(orb);
            try { orb.It.Explode(new global::ExplosiveParams(orb.It.m_damage, false)); }
            finally
            {
                Hide(orb, where);
                var burst = EffectCopy.Make(MineBurst(orb), where, false, "orb burst");
                if (burst != null) Object.Destroy(burst, BlastLasts);
            }
        }

        // The look of a flying mine going off. The orb's own blast shows nothing.
        private static GameObject MineBurst(Orb orb)
        {
            foreach (var mine in Resources.FindObjectsOfTypeAll<global::FlyingMine>())
                if (mine.m_cExplosionEffectPrefab != null) return mine.m_cExplosionEffectPrefab;
            foreach (var other in Resources.FindObjectsOfTypeAll<global::ProximityMine>())
                if (other.m_cExplosionEffectPrefab != null) return other.m_cExplosionEffectPrefab;
            foreach (var any in Resources.FindObjectsOfTypeAll<global::Explosive>())
                if (any.m_cExplosionEffectPrefab != null) return any.m_cExplosionEffectPrefab;
            Probe.Note($"ORB {Name(orb)}: no explosion to show");
            return null;
        }

        private static void Hide(Orb orb, Vector3 where)
        {
            orb.HiddenModels.Clear();
            orb.HiddenColliders.Clear();
            orb.HiddenLights.Clear();
            foreach (var model in orb.Whole.GetComponentsInChildren<Renderer>())
                if (model.enabled)
                {
                    model.enabled = false;
                    orb.HiddenModels.Add(model);
                }
            foreach (var solid in orb.Whole.GetComponentsInChildren<Collider>())
                if (solid.enabled)
                {
                    solid.enabled = false;
                    orb.HiddenColliders.Add(solid);
                }
            foreach (var light in orb.Whole.GetComponentsInChildren<Light>())
                if (light.enabled)
                {
                    light.enabled = false;
                    orb.HiddenLights.Add(light);
                }
            SwitchOffScanners(orb, where);
        }

        // The scanners an orb carries are things of their own: left on, they would hang and look about in empty air.
        private static void SwitchOffScanners(Orb orb, Vector3 where)
        {
            var parts = new List<Component>();
            foreach (var detector in Object.FindObjectsOfType<global::MovementDetector>()) parts.Add(detector);
            foreach (var laser in Object.FindObjectsOfType<global::ScannerLaser>()) parts.Add(laser);

            foreach (var part in parts)
            {
                if (part == null || !part.gameObject.activeSelf) continue;
                var distance = Vector3.Distance(where, part.transform.position);
                var mounted = part.transform.IsChildOf(orb.Whole) || distance <= MountedReach;
                if (distance <= MountedReach * 4f || mounted)
                    Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB {0} scanner {1} at {2:F2}: {3}", Name(orb),
                        Path(part.transform), distance, mounted ? "switched off" : "left on"));
                if (!mounted || orb.It.transform.IsChildOf(part.transform)) continue;
                part.gameObject.SetActive(false);
                orb.SwitchedOff.Add(part.gameObject);
            }
        }

        private static void Revive(Orb orb)
        {
            foreach (var model in orb.HiddenModels)
                if (model != null) model.enabled = true;
            foreach (var solid in orb.HiddenColliders)
                if (solid != null) solid.enabled = true;
            foreach (var light in orb.HiddenLights)
                if (light != null) light.enabled = true;
            foreach (var scanner in orb.SwitchedOff)
                if (scanner != null) scanner.SetActive(true);
            orb.HiddenModels.Clear();
            orb.HiddenColliders.Clear();
            orb.HiddenLights.Clear();
            orb.SwitchedOff.Clear();
            orb.Destroyed = false;
        }

        // A burning brewnade leaves the orb alight for a while: the looks of the game's own fire, carried along.
        private static void SetOnFire(Orb orb)
        {
            if (orb.Fire != null) return;
            var grid = Object.FindObjectOfType<global::BrewGrid>();
            var fire = grid == null ? null : grid.mBreakableFirePrefab;
            if (fire == null)
            {
                Probe.Note($"ORB {Name(orb)}: no fire to put on it (brew grid {(grid == null ? "not found" : "has none")})");
                return;
            }
            orb.Fire = EffectCopy.Make(fire.gameObject, Centre(orb), true, "orb fire");
            if (orb.Fire != null) Object.Destroy(orb.Fire, OrbRules.BurningSeconds);
        }

        private static void PutOutFire(Orb orb)
        {
            if (orb.Fire != null) Object.Destroy(orb.Fire);
            orb.Fire = null;
        }

        private static bool IsDestroyed(global::ChantSuppressor it)
            => Orbs.TryGetValue(it.GetInstanceID(), out var orb) && orb.Destroyed;

        private static void DestroyedSeesNothing(global::ChantSuppressor __instance, ref bool __result)
        {
            if (!__result) return;
            var destroyed = false;
            Guard.Run(Feature, () => destroyed = IsDestroyed(__instance));
            if (destroyed) __result = false;
        }

        private static bool DestroyedZapsNobody(global::ChantSuppressor __instance)
        {
            var zap = true;
            Guard.Run(Feature, () => zap = !IsDestroyed(__instance));
            return zap;
        }

        private static void AtCheckpoint(global::ChantSuppressor __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (Orbs.TryGetValue(__instance.GetInstanceID(), out var orb))
                    orb.DestroyedAtCheckpoint = orb.Destroyed;
            });
        }

        private static void AfterRestore(global::ChantSuppressor __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!Orbs.TryGetValue(__instance.GetInstanceID(), out var orb)) return;
                OnTheirWay.RemoveAll(thrown => thrown.Orb == orb);
                PutOutFire(orb);
                if (orb.DestroyedAtCheckpoint) return;
                if (orb.Destroyed) Probe.Note($"ORB {Name(orb)} is back with the checkpoint");
                Revive(orb);
                orb.Damage = new OrbDamage();
            });
        }

        // ---- finding orbs ------------------------------------------------------------------------------------

        private static Vector3? Step(Dictionary<int, (Vector3 Position, float Time)> seen, int id, Vector3 to)
        {
            var now = Time.time;
            var known = seen.TryGetValue(id, out var last) && now - last.Time <= ForgetAfterSeconds;
            seen[id] = (to, now);
            if (!known) return null;
            var length = (to - last.Position).magnitude;
            return length < SmallestStep || length > LongestFlightPerFrame ? (Vector3?)null : last.Position;
        }

        private static Orb FindHit(Vector3 from, Vector3 to, Transform flying, float extraReach, out Vector3 impact,
            out Vector3 normal, string tellMisses = null)
        {
            impact = to;
            normal = Vector3.up;
            Refresh();
            foreach (var orb in Orbs.Values)
            {
                if (orb.It == null || orb.Destroyed || !orb.It.isActiveAndEnabled) continue;
                var centre = Centre(orb);
                var radius = orb.Radius + extraReach;
                if (!Sweep.Reaches(ToNumerics(from), ToNumerics(to), ToNumerics(centre), radius, out var closest,
                        out var distance))
                {
                    if (tellMisses != null && distance <= NearMissDistance)
                        Miss(orb, tellMisses, "passed by", distance);
                    continue;
                }
                string blocker = null;
                foreach (var leg in Sweep.SightLegs(ToNumerics(from), closest, ToNumerics(centre)))
                {
                    blocker = MineSensor.Blocker(ToUnity(leg.From), ToUnity(leg.To), orb.Whole, flying);
                    if (blocker != null) break;
                }
                if (blocker != null)
                {
                    if (tellMisses != null) Miss(orb, tellMisses, $"blocked by {blocker}", distance);
                    continue;
                }
                impact = ToUnity(Sweep.EntryPoint(ToNumerics(from), ToNumerics(to), ToNumerics(centre), radius));
                normal = (impact - centre).normalized;
                return orb;
            }
            return null;
        }

        private static void Miss(Orb orb, string what, string why, float distance)
        {
            if (!Notes.ShouldLog($"miss:{what}:{why}", Time.realtimeSinceStartup, out _)) return;
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB miss {0} vs {1}: {2} at {3:F2} (hit radius {4:F2})",
                what, Name(orb), why, distance, orb.Radius));
        }

        private static Orb OrbWith(Transform part)
        {
            Refresh();
            return Orbs.Values.FirstOrDefault(orb => orb.It != null && part.IsChildOf(orb.Whole));
        }

        // What moves when the orb moves, for things that stick to it.
        private static Transform MovingPart(Orb orb)
        {
            var model = orb.Models.FirstOrDefault(m => m != null && m.enabled);
            return model != null ? model.transform : orb.It.transform;
        }

        private static void Refresh()
        {
            if (Time.realtimeSinceStartup < _nextRefresh) return;
            _nextRefresh = Time.realtimeSinceStartup + 1f;

            foreach (var gone in Orbs.Where(pair => pair.Value.It == null).Select(pair => pair.Key).ToList())
                Orbs.Remove(gone);
            foreach (var found in Object.FindObjectsOfType<global::ChantSuppressor>())
            {
                var id = found.GetInstanceID();
                if (Orbs.ContainsKey(id)) continue;
                var field = found.TryCast<global::ProximitySuppressor>();
                if (field != null && field.greeterRef != null)   // a Greeter's own field
                {
                    if (LeftAlone.Add(id)) Probe.Note($"ORB left alone, belongs to a Greeter: {Path(found.transform)}");
                    continue;
                }

                var whole = WholeOf(found.transform);
                var models = Meshes(whole);
                var orb = new Orb { It = found, Whole = whole, Models = models };
                var size = 0f;
                if (TryBounds(models, out var bounds))
                    size = Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z));
                orb.Radius = Mathf.Max(SmallestOrbRadius, MineRules.HitRadius(size));
                Orbs[id] = orb;
                Describe(orb, size);
            }
        }

        // The script that makes an orb can sit on one part of it. The whole orb is the highest thing above it that
        // still holds only this one orb and no character, and nothing big or far off.
        private static Transform WholeOf(Transform part)
        {
            var whole = part;
            for (var above = part.parent; above != null; above = above.parent)
            {
                if (above.GetComponentsInChildren<global::ChantSuppressor>(true).Length != 1) break;
                if (above.GetComponentsInChildren<global::Character>(true).Length != 0) break;
                if (above.GetComponentsInChildren<Transform>(true).Length > 150) break;
                if (!HoldsOrbPartsOnly(above, part.position)) break;
                whole = above;
            }
            return whole;
        }

        // Every mesh and every solid in the group. Scanners and their light cones do not count: they are dealt with
        // as scanners.
        private static bool HoldsOrbPartsOnly(Transform group, Vector3 orb)
        {
            foreach (var model in group.GetComponentsInChildren<Renderer>(true))
            {
                if (model.TryCast<MeshRenderer>() == null && model.TryCast<SkinnedMeshRenderer>() == null) continue;
                if (!OfAScanner(model) && !Fits(model.bounds, orb)) return false;
            }
            foreach (var solid in group.GetComponentsInChildren<Collider>(true))
                if (!solid.isTrigger && !OfAScanner(solid) && !Fits(solid.bounds, orb))
                    return false;
            return true;
        }

        private static bool OfAScanner(Component part)
            => part.GetComponentInParent<global::MovementDetector>() != null
               || part.GetComponentInParent<global::ScannerLaser>() != null;

        // Something switched off measures as nothing at the middle of the world: it says nothing either way.
        private static bool Fits(Bounds bounds, Vector3 orb)
        {
            var extents = bounds.extents;
            var halfSize = Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z));
            return halfSize <= 0f || OrbRules.IsPartOfOrb(Vector3.Distance(bounds.center, orb), halfSize);
        }

        private static Renderer[] Meshes(Transform of)
            => of.GetComponentsInChildren<Renderer>()
                .Where(r => (r.TryCast<MeshRenderer>() != null || r.TryCast<SkinnedMeshRenderer>() != null)
                            && Mathf.Max(r.bounds.extents.x, Mathf.Max(r.bounds.extents.y, r.bounds.extents.z)) <= LargestOrbPart)
                .ToArray();

        // How an orb is put together, once for each, so that a hit that does not register can be explained.
        private static void Describe(Orb orb, float size)
        {
            var centre = Centre(orb);
            var solids = orb.Whole.GetComponentsInChildren<Collider>().Take(12).Select(c => string.Format(
                CultureInfo.InvariantCulture, "{0}{1} at {2:F1}", c.gameObject.name, c.isTrigger ? "(trigger)" : "",
                Vector3.Distance(c.bounds.center, centre)));
            Probe.Note(string.Format(CultureInfo.InvariantCulture,
                "ORB found {0}: kind {1}, script on {2}, whole {3}, model radius {4:F2}, hit radius {5:F2}, " +
                "centre {6:F2} from the script, meshes {7}, colliders [{8}]",
                Name(orb), orb.It.GetIl2CppType().Name, Path(orb.It.transform), orb.Whole.name, size, orb.Radius,
                Vector3.Distance(centre, orb.It.transform.position), orb.Models.Length, string.Join(", ", solids)));
        }

        private static string Path(Transform item)
        {
            var path = item.name;
            for (var above = item.parent; above != null && path.Length < 160; above = above.parent)
                path = above.name + "/" + path;
            return path;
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

        private static Vector3 Centre(Orb orb)
            => TryBounds(orb.Models, out var bounds) ? bounds.center : orb.It.transform.position;

        private static string Name(Orb orb) => orb.It == null ? "(gone)" : orb.It.gameObject.name;

        private static NumericsVector ToNumerics(Vector3 v) => new NumericsVector(v.x, v.y, v.z);

        private static Vector3 ToUnity(NumericsVector v) => new Vector3(v.X, v.Y, v.Z);
    }
}
