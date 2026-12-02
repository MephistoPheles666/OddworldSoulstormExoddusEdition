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
    /// two magazines from a possessed slig's gun, and by three seconds of flamethrower. Other thrown things bounce off or break on them. The game can
    /// blow an orb up but never notices it being hit, so the mod does the noticing. This includes the orbs the
    /// Greeters carry.
    /// </summary>
    internal static class ZapperOrbs
    {
        private const string Feature = "ZapperOrbsDestructible";
        private const float LongestFlightPerFrame = 30f;
        private const float LongestShotPerFrame = 100f;  // the fastest guns cover over thirty units in a frame
        private const float PopLasts = 3f;
        private const float StickDepth = 0.5f;           // a sticky bomb sits at half the orb's radius         // a sticky bomb sits this far into the surface
        private const float BulletReach = MeshShape.ShotSize - MeshShape.ThrownSize;   // a bullet is smaller than a throw
        private const float SoundLasts = 8f;
        private const float AtTheOrb = 0.5f;             // a bottle breaking this far outside an orb still broke on it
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
        private const float NearMissDistance = 5f;
        private const float BlastLasts = 6f;

        private sealed class Orb
        {
            public global::ChantSuppressor It;
            public Transform Whole;     // everything that belongs to this orb: the script can sit on a part of it
            public readonly List<GameObject> SwitchedOff = new List<GameObject>();     // its scanners
            public readonly List<Light> HiddenLights = new List<Light>();
            // The places that can be hit, each with its own size: the orb, and for a Greeter's also its body.
            // A shaped part is one mesh, struck where it is seen; otherwise a ball around its meshes.
            public readonly List<(Renderer[] Models, float Radius, bool Shaped)> Parts =
                new List<(Renderer[], float, bool)>();
            public Vector3? StruckAt3D;          // on a shaped part: the point of its surface last struck
            public Transform StruckMesh;
            public Renderer[] Models => Body;
            public float Radius => BodyRadius;
            public Renderer[] Body = new Renderer[0];     // every solid piece: its middle and size come from these
            public float BodyRadius = 1f;
            public global::Greeter Greeter;     // set if the orb is a Greeter's: then the whole Greeter goes
            public OrbDamage Damage = new OrbDamage();
            public readonly FlameClock Flame = new FlameClock();
            public bool Destroyed;
            public bool DestroyedAtCheckpoint;
            public float StruckAt = float.NegativeInfinity;   // by something thrown
            public GameObject Fire;
            public BrewCoat Brew = new BrewCoat();
            public BrewGoo Goo;
            public global::HeatSensor Heat;                  // a Greeter's own fire
            public readonly FireClock Burning = new FireClock();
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
        private static readonly ContactMemory Contacts = new ContactMemory(SameContact);
        private static readonly Dictionary<int, (Vector3 Position, float Time)> Pickups =
            new Dictionary<int, (Vector3, float)>();
        private static readonly Dictionary<int, (Vector3 Position, float Time)> Drops =
            new Dictionary<int, (Vector3, float)>();
        private static readonly CallGate Notes = new CallGate(40, 1.0);
        private static float _nextRefresh;

        public static bool Installed { get; private set; }

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "OnEnterPool"),
                prefix: new HarmonyMethod(typeof(ZapperOrbs), nameof(BeforeObjectIsStored)));
            harmony.Patch(AccessTools.Method(typeof(global::ThrowablePickup), "OddFixedUpdate"),
                prefix: new HarmonyMethod(typeof(ZapperOrbs), nameof(BeforeThrownStep)));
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

            // A Greeter's orb also hurts and warns from its own frame update, so a destroyed one gets none.
            harmony.Patch(AccessTools.Method(typeof(global::ProximitySuppressor), "OddUpdate"), prefix: harmless);
            harmony.Patch(AccessTools.Method(typeof(global::Greeter), "ZapCharacter"),
                prefix: new HarmonyMethod(typeof(ZapperOrbs), nameof(DestroyedGreeterZapsNobody)));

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
            harmony.Patch(AccessTools.Method(typeof(global::Greeter), "StoreState"),
                postfix: new HarmonyMethod(typeof(ZapperOrbs), nameof(AtGreeterCheckpoint)));
            harmony.Patch(AccessTools.Method(typeof(global::Greeter), "RestoreState"),
                postfix: new HarmonyMethod(typeof(ZapperOrbs), nameof(AfterGreeterRestore)));
            Installed = true;
        }

        /// <summary>Once a frame: explosives that have gone off, and flames.</summary>
        // Sticky bombs on an orb: held where they struck, however the game lets them slip or fall.
        private static readonly List<(global::ThrowablePickup Bomb, Transform On, Vector3 Local)> Pinned =
            new List<(global::ThrowablePickup, Transform, Vector3)>();

        private static void KeepPinned()
        {
            for (var i = Pinned.Count - 1; i >= 0; i--)
            {
                var (bomb, on, local) = Pinned[i];
                if (bomb == null || on == null || !bomb.gameObject.activeInHierarchy)
                {
                    Pinned.RemoveAt(i);
                    continue;
                }
                bomb.transform.position = on.TransformPoint(local);
                var body = bomb.GetComponent<Rigidbody>();
                if (body != null && !body.isKinematic) body.velocity = Vector3.zero;
            }
        }

        public static void Tick()
        {
            if (!Installed) return;
            Guard.Run(Feature, () =>
            {
                KeepPinned();
                var now = Time.time;
                for (var i = OnTheirWay.Count - 1; i >= 0; i--)
                {
                    var thrown = OnTheirWay[i];
                    var gone = thrown.Pickup == null || !thrown.Pickup.gameObject.activeInHierarchy;
                    if (!gone && now < thrown.GiveUpAt) continue;
                    OnTheirWay.RemoveAt(i);
                    if (gone) Harm(thrown.Orb, ShareOf(thrown.Orb, thrown.Item), thrown.Item);
                    else Probe.Note($"ORB {Name(thrown.Orb)}: {thrown.Item} never went off, not counted");
                }

                foreach (var orb in Orbs.Values)
                {
                    if (orb.It == null) continue;
                    if (orb.Fire != null) orb.Fire.transform.position = Centre(orb);
                }

                foreach (var orb in Orbs.Values.ToList())
                    if (orb.It != null && !orb.Destroyed && orb.Brew.BlowsUp(now))
                        Harm(orb, OrbRules.BlastShare, "the burning brew");

                foreach (var orb in Orbs.Values.ToList())
                {
                    if (orb.It == null || orb.Destroyed || orb.Heat == null) continue;
                    var alight = false;
                    Guard.Run(Feature, () => alight = orb.Heat.IsOnFire);
                    if (orb.Burning.Add(alight, Time.deltaTime))
                        Harm(orb, OrbRules.BlastShare, "burning for a minute");
                }

                // Flames from a flamethrower set the orb alight: a Greeter the game's way, a plain one with the same fire.
                foreach (var orb in Orbs.Values.ToList())
                {
                    if (orb.It == null || orb.Destroyed || !orb.Flame.IsBurningAt(now)) continue;
                    var alight = false;
                    if (orb.Heat != null) Guard.Run(Feature, () => alight = orb.Heat.IsOnFire);
                    if (orb.Greeter != null && !alight) Ignite(orb);
                    else if (orb.Greeter == null && orb.Fire == null) SetOnFire(orb, OrbRules.BurningSeconds);
                }

                foreach (var orb in Orbs.Values.ToList())
                    if (orb.It != null && !orb.Destroyed && orb.Flame.IsBurningAt(now))
                        Harm(orb, orb.Greeter == null
                            ? OrbRules.FlameShare(Time.deltaTime)
                            : OrbRules.GreeterFlameShare(Time.deltaTime, TankSeconds()), "flames");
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

        private static bool FirstContact(global::ThrowablePickup pickup, Orb orb)
            => Contacts.First(pickup.GetInstanceID(), orb.It.GetInstanceID(), Time.time);

        // The game puts an object that broke or vanished back into its store and hands the very same object to the
        // next throw, at once. So its flight is over here: nothing remembered about it may pass to the next one.
        private static void BeforeObjectIsStored(global::ThrowablePickup __instance)
        {
            Guard.Run(Feature, () =>
            {
                var id = __instance.GetInstanceID();
                Contacts.Forget(id);
                Pickups.Remove(id);
                foreach (var thrown in OnTheirWay)
                    if (thrown.Pickup != null && thrown.Pickup.GetInstanceID() == id)
                        thrown.Pickup = null;     // gone off: counted at the next tick
            });
        }

        private static void Strike(Orb orb, global::ThrowablePickup pickup, Vector3 impact, Vector3 normal,
            Vector3 arriving, Rigidbody body)
        {
            var item = pickup.ItemID.ToString();
            pickup.transform.position = impact;
            Pickups[pickup.GetInstanceID()] = (impact, Time.time);
            if (OrbRules.SwallowedByOrb(item))
            {
                Swallow(orb, pickup, item, Surface(orb, impact));
                return;
            }
            Count(orb, pickup, item);

            var struck = MovingPart(orb);
            if (item == "StickyFizzyPow")
            {
                var place = StickingPlace(orb, impact);
                pickup.StickTo(struck, place);
                Pinned.Add((pickup, struck, struck.InverseTransformPoint(place)));
                Probe.Note(string.Format(CultureInfo.InvariantCulture,
                    "ORB {0}: sticky bomb put {1:F2} from the orb's middle, the game left it {2:F2} from where asked",
                    Name(orb), (place - Centre(orb)).magnitude, (pickup.transform.position - place).magnitude));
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
            Brew(orb, item);
            if (OrbRules.PopsOnContact(item))
            {
                var pop = EffectCopy.Make(MineBurst(orb), Surface(orb, pickup.transform.position), false,
                    "stun mine pop", OrbRules.PopSize);
                if (pop != null) Object.Destroy(pop, PopLasts);
            }
            if (!OrbRules.IsThrownExplosive(item)) return;
            OnTheirWay.Add(new Thrown
            {
                Orb = orb,
                Pickup = pickup,
                Item = item,
                GiveUpAt = Time.time + (item == "StickyFizzyPow" ? FuseWithin : BreaksWithin),
            });
        }

        // A bottle that broke on the orb the game's way would spill onto the floor below, brew and fire included.
        // So on an orb it is taken out of the world instead: its splash or burst is shown and nothing falls.
        private static void Swallow(Orb orb, global::ThrowablePickup pickup, string item, Vector3 at)
        {
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB {0} struck by {1} (harm so far {2:F2})",
                Name(orb), item, orb.Damage.Total));
            orb.StruckAt = Time.time;
            ShowBreaking(pickup, at);
            SoundBreaking(pickup, at);
            Brew(orb, item);
            pickup.RemoveFromGameWorld();
            if (OrbRules.SetsItOnFire(item) && !orb.Brew.Burning && !Ignite(orb)) SetOnFire(orb, OrbRules.BurningSeconds);
            if (OrbRules.IsThrownExplosive(item)) Harm(orb, ShareOf(orb, item), item);
        }

        // Brew coats the orb; a flare striking a coated one lights it.
        private static void Brew(Orb orb, string item)
        {
            var wasCoated = orb.Brew.Coated;
            var lit = orb.Brew.Strike(item, Time.time);
            if (!wasCoated && orb.Brew.Coated)
            {
                Probe.Note($"ORB {Name(orb)} is coated in brew");
                Guard.Run(Feature, () => orb.Goo = BrewGoo.Put(orb.Whole, ModelsToCoat(orb)));
            }
            if (!lit) return;
            Probe.Note($"ORB {Name(orb)}: the brew on it is set alight, it blows up in {OrbRules.BrewBurnSeconds:F0} s");
            if (Ignite(orb)) return;
            PutOutFire(orb);
            SetOnFire(orb, OrbRules.BrewBurnSeconds + 5f);
        }

        // A plain orb is coated on its own pieces. A Greeter is coated all over its body: its pieces here are only
        // the orb and the light, the body is a model of its own. The light sheet stays as it is.
        private static IEnumerable<Renderer> ModelsToCoat(Orb orb)
        {
            var own = orb.Parts.SelectMany(part => part.Models).ToList();
            if (orb.Greeter == null) return own;
            var beam = orb.Greeter.lightBeamTransform;
            var body = orb.Whole.GetComponentsInChildren<Renderer>()
                .Where(r => r.TryCast<MeshRenderer>() != null || r.TryCast<SkinnedMeshRenderer>() != null)
                .Where(r => beam == null || !r.transform.IsChildOf(beam));
            return own.Concat(body).Distinct().ToList();
        }

        // A Greeter has a burning of its own, with its own flames: set alight, it burns the way the game has it burn.
        private static bool Ignite(Orb orb)
        {
            if (orb.Heat == null) return false;
            Guard.Run(Feature, () =>
            {
                orb.Heat.ForceIgnite(true);
                Probe.Note($"ORB {Name(orb)}: set alight the game's way, burning now: {orb.Heat.IsOnFire}");
            });
            return true;
        }

        // A bottle taken off an orb never breaks the game's way, so its sounds are played for it: the breaking, and
        // for a brewnade the bang its burst would make. They sound from a spot of their own, as the bottle is gone.
        private static void SoundBreaking(global::ThrowablePickup pickup, Vector3 at)
        {
            var speaker = new GameObject("ExoddusMod sound");
            speaker.transform.position = at;
            Object.Destroy(speaker, SoundLasts);
            Guard.Run(Feature, () => pickup.audioEvents.PlayBreak(speaker));
            Guard.Run(Feature, () =>
            {
                var prefab = pickup.spawnPrefabOnBreak;
                var burst = prefab == null ? null : prefab.GetComponent<global::Explosion>();
                if (burst != null && burst.soundEffect != null) burst.soundEffect.Post(speaker);
            });
        }

        private static void ShowBreaking(global::ThrowablePickup pickup, Vector3 at)
        {
            var bottle = pickup.TryCast<global::BottlePickup>();
            var prefab = pickup.spawnPrefabOnBreak;
            var splash = bottle != null && !OrbRules.IsThrownExplosive(pickup.ItemID.ToString());
            if (splash || prefab == null) prefab = bottle == null ? null : bottle.characterSplashPrefab;
            var shown = EffectCopy.Make(prefab, at, false, "breaking on an orb");
            if (shown == null) return;
            Object.Destroy(shown, BlastLasts);
            if (splash) Guard.Run(Feature, () => bottle.SetSplashColor(shown, bottle.liquidColor));
        }

        // The game's own collision can reach first: a Greeter's body is a tall capsule of its own, wider at its ends than
        // the shape seen. What that collision would do with the thing is replaced where it matters: bottles and bursts
        // would spill, bombs would roll off, a flare would not light the brew.
        private static bool BeforeGameBreaks(global::ThrowablePickup __instance, Transform hitTransform)
        {
            var theGames = true;
            Guard.Run(Feature, () =>
            {
                var item = __instance.ItemID.ToString();
                if (!OrbRules.NeedsTheModsHandling(item)) return;

                // By where the thing is; or, on a Greeter, by what it ran into: the body, not the light.
                var at = __instance.transform.position;
                var orb = FindHit(at, at, __instance.transform, AtTheOrb, out var impact, out var normal);
                if (orb == null) orb = GreetersBody(hitTransform);
                if (orb == null || orb.Destroyed) return;

                if (OrbRules.SwallowedByOrb(item))
                {
                    theGames = false;
                    if (FirstContact(__instance, orb)) Swallow(orb, __instance, item, Surface(orb, impact));
                    return;
                }
                if (!FirstContact(__instance, orb)) return;     // already taken care of: the game goes on
                theGames = false;

                var body = __instance.GetComponent<Rigidbody>();
                var arriving = body != null ? body.velocity : Vector3.zero;
                if (orb.StruckAt3D == null) orb.StruckAt3D = at;
                Probe.Note($"ORB {Name(orb)}: the game's own collision with {item} taken over");
                Strike(orb, __instance, at, (at - Centre(orb)).normalized, arriving, body);
            });
            return theGames;
        }

        // Is this the body of a Greeter? Not its light, which is no solid thing.
        private static Orb GreetersBody(Transform part)
        {
            if (part == null) return null;
            Refresh();
            foreach (var orb in Orbs.Values)
            {
                if (orb.It == null || orb.Greeter == null || orb.Destroyed || !part.IsChildOf(orb.Greeter.transform)) continue;
                var beam = orb.Greeter.lightBeamTransform;
                if (beam == null || !part.IsChildOf(beam)) return orb;
            }
            return null;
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
                if (length <= 0f || length > LongestShotPerFrame) return;
                var orb = FindHit(from, to, __instance.transform, BulletReach, out var impact, out var normal);
                if (orb == null) return;

                var shooter = __instance.sligOwner;
                if (!OrbRules.GunfireHarms(shooter != null, shooter != null && shooter.IsPossessed))
                {
                    if (Notes.ShouldLog("stray", Time.realtimeSinceStartup, out _))
                        Probe.Note($"ORB {Name(orb)}: a shot from {(shooter == null ? "no slig" : shooter.gameObject.name)}, not possessed, passes");
                    return;
                }

                var magazine = MagazineOf(__instance);
                Impact(__instance, Surface(orb, impact), normal);   // before the harm: destroying hides the orb
                Harm(orb, OrbRules.ShotShare(magazine), "gunfire");
            });
        }

        // What the game does when a bullet strikes a wall: its sparks and ricochet sound, and the bullet is gone.
        private static void Impact(global::Projectile bullet, Vector3 at, Vector3 normal)
        {
            if (!bullet.gameObject.activeInHierarchy) return;
            bullet.transform.position = at;
            bullet.SpawnNonCharacterHitFX(at, normal);
            bullet.StopSoundEvents();
            global::PoolManager.Instance.PoolObjectInstance(bullet.gameObject, false);
        }

        // The point of the visible surface towards where something came from.
        private static Vector3 Surface(Orb orb, Vector3 from)
        {
            if (orb.StruckAt3D != null) return orb.StruckAt3D.Value;

            var centre = Centre(orb);
            var way = from - centre;
            var visible = Mathf.Max(0.2f, orb.Radius - MineRules.ObjectMargin);
            return way.sqrMagnitude < 0.0001f ? centre : centre + way.normalized * visible;
        }

        // A sticky bomb clings on the orb itself, not out at the edge of the larger shape that is hit.
        private static Vector3 StickingPlace(Orb orb, Vector3 from)
        {
            var centre = Centre(orb);
            var way = from - centre;
            if (way.sqrMagnitude < 0.0001f) return centre;
            return centre + way.normalized * Mathf.Max(0.05f, (orb.Radius - MineRules.ObjectMargin) * StickDepth);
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
            Guard.Run(Feature, () => SmokeKeeper.Record(__instance.CentrePoint));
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

        // A custom cloud uses the native Explosion prefab, so it has no Explosive sender for AfterExplosive.
        internal static void GasBlast(Vector3 from, float radius)
        {
            if (!Installed) return;
            Guard.Run(Feature, () =>
            {
                Refresh();
                foreach (var orb in Orbs.Values.ToList())
                    if (orb.It != null && !orb.Destroyed && orb.It.isActiveAndEnabled
                        && Vector3.Distance(from, Centre(orb)) <= radius + orb.Radius)
                        Harm(orb, OrbRules.BlastShare, "a possessed brew cloud");
            });
        }

        private static float ShareOf(Orb orb, string item) => OrbRules.ShareOf(item, orb.Greeter != null);

        private static float _tankSeconds;

        // How long a full flamethrower tank sprays, from the game's own figures.
        private static float TankSeconds()
        {
            if (_tankSeconds > 0f) return _tankSeconds;
            var manager = global::InventoryManager.Instance;
            var tank = manager == null ? null : manager.GetBackPackDefinitionByItemID(global::ItemID.FlameThrower);
            var fuel = tank == null ? 0f : tank.MaxFillAmount;
            var burnt = tank == null ? 0f : tank.ConsumedFuelPerSecond;
            _tankSeconds = OrbRules.TankSeconds(fuel, burnt);
            Probe.Note(string.Format(CultureInfo.InvariantCulture,
                "ORB flamethrower tank: fuel {0:F0}, burnt per second {1:F1}, lasts {2:F1} s", fuel, burnt, _tankSeconds));
            return _tankSeconds;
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
            WashOff(orb);
            if (orb.Greeter != null) Guard.Run(Feature, () => orb.Greeter.StopAudio());
            if (orb.Heat != null) Guard.Run(Feature, () => orb.Heat.QuenchFire());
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
            if (orb.Destroyed && orb.Greeter != null) Guard.Run(Feature, () => orb.Greeter.StartAudioLoops());
            orb.Destroyed = false;
        }

        // A burning brewnade leaves the orb alight for a while: the looks of the game's own fire, carried along.
        private static void SetOnFire(Orb orb, float seconds)
        {
            if (orb.Fire != null) return;
            var grid = Object.FindObjectOfType<global::BrewGrid>();
            var greeters = GreetersFire();
            var fire = greeters != null ? greeters : grid == null ? null : grid.mBreakableFirePrefab == null ? null : grid.mBreakableFirePrefab.gameObject;
            if (fire == null)
            {
                Probe.Note($"ORB {Name(orb)}: no fire to put on it (brew grid {(grid == null ? "not found" : "has none")})");
                return;
            }
            orb.Fire = EffectCopy.Make(fire, Centre(orb), true, greeters != null ? "orb fire (a Greeter fire)" : "orb fire", OrbRules.FireSize);
            if (orb.Fire != null) Object.Destroy(orb.Fire, seconds);
        }

        // The fire a burning Greeter shows, if one is burning or has burnt: the zapper is given the same.
        private static GameObject GreetersFire()
        {
            foreach (var heat in Resources.FindObjectsOfTypeAll<global::HeatSensor>())
            {
                GameObject fx = null;
                Guard.Run(Feature, () => fx = heat.FireFX);
                if (fx != null && fx.GetComponentInChildren<ParticleSystem>(true) != null) return fx;
            }
            return null;
        }

        private static void WashOff(Orb orb)
        {
            if (orb.Goo != null) Guard.Run(Feature, () => orb.Goo.WashOff());
            orb.Goo = null;
            orb.Brew = new BrewCoat();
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

        private static bool DestroyedGreeterZapsNobody(global::Greeter __instance)
        {
            var zap = true;
            Guard.Run(Feature, () => zap = !IsGone(__instance));
            return zap;
        }

        /// <summary>Has this Greeter been destroyed? (It stays in the scene, unseen.)</summary>
        public static bool IsGone(global::Greeter greeter)
            => OrbsOf(greeter).Any(orb => orb.Destroyed);

        private static IEnumerable<Orb> OrbsOf(global::Greeter greeter)
            => Orbs.Values.Where(orb => orb.It != null && orb.Greeter != null
                && orb.Greeter.GetInstanceID() == greeter.GetInstanceID());

        private static void AtGreeterCheckpoint(global::Greeter __instance)
        {
            Guard.Run(Feature, () =>
            {
                foreach (var orb in OrbsOf(__instance).ToList()) AtCheckpoint(orb.It);
            });
        }

        private static void AfterGreeterRestore(global::Greeter __instance)
        {
            Guard.Run(Feature, () =>
            {
                foreach (var orb in OrbsOf(__instance).ToList()) AfterRestore(orb.It);
            });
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
                WashOff(orb);
                orb.Burning.Reset();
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
            var camera = Camera.main;
            foreach (var orb in Orbs.Values)
            {
                if (orb.It == null || orb.Destroyed || !orb.It.isActiveAndEnabled) continue;
                for (var part = 0; part < orb.Parts.Count; part++)
                {
                    if (orb.Parts[part].Shaped)
                    {
                        if (!MeetsShape(orb, orb.Parts[part].Models[0], camera, from, to, extraReach, flying,
                                tellMisses, out impact, out normal))
                            continue;
                        return orb;
                    }
                    var centre = CentreOf(orb, part);
                    var size = orb.Parts[part].Radius;
                    var radius = size + extraReach;
                    var behind = 0f;
                    if (!Sweep.Reaches(ToNumerics(from), ToNumerics(to), ToNumerics(centre), radius, out var closest,
                            out var distance))
                    {
                        // Not in the world; but does it cross the orb on screen? Some orbs hang behind the lane.
                        var seen = camera == null ? null : SeenOnScreen.AtDepthOf(
                            ToNumerics(camera.transform.position), ToNumerics(camera.transform.forward),
                            ToNumerics(centre), ToNumerics(to));
                        if (seen == null)
                        {
                            if (tellMisses != null && distance <= NearMissDistance)
                                Miss(orb, tellMisses, "passed by", distance);
                            continue;
                        }
                        var apart = Vector3.Distance(centre, ToUnity(seen.Value.Where));
                        centre = ToUnity(seen.Value.Where);
                        radius = size * seen.Value.Scale + extraReach;
                        if (!Sweep.Reaches(ToNumerics(from), ToNumerics(to), ToNumerics(centre), radius, out closest,
                                out var across))
                        {
                            if (tellMisses != null && Mathf.Min(distance, across) <= NearMissDistance)
                                Miss(orb, tellMisses, string.Format(CultureInfo.InvariantCulture,
                                    "passed by on screen too (orb {0:F1} off in depth, world {1:F2}), on screen", apart,
                                    distance), across);
                            continue;
                        }
                        behind = apart;
                        distance = across;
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
                    if (behind > 0.5f && Notes.ShouldLog($"seen:{orb.It.GetInstanceID()}", Time.realtimeSinceStartup, out _))
                        Probe.Note(string.Format(CultureInfo.InvariantCulture,
                            "ORB {0} crossed on screen, {1:F1} off in depth", Name(orb), behind));
                    impact = ToUnity(Sweep.EntryPoint(ToNumerics(from), ToNumerics(to), ToNumerics(centre), radius));
                    normal = (impact - centre).normalized;
                    orb.StruckAt3D = null;
                    orb.StruckMesh = null;
                    return orb;
                }
            }
            return null;
        }

        // A Greeter is struck where its pieces are seen: each mesh in the shape of its own box, in the world or, if it
        // hangs behind the lane, across the screen.
        private static bool MeetsShape(Orb orb, Renderer model, Camera camera, Vector3 from, Vector3 to,
            float extraReach, Transform flying, string tellMisses, out Vector3 impact, out Vector3 normal)
        {
            impact = to;
            normal = Vector3.up;
            if (model == null || !model.enabled) return false;

            var bounds = model.bounds;
            var centre = bounds.center;
            var half = bounds.extents;
            var margin = MeshShape.ThrownSize + extraReach;
            var scale = 1f;
            var hit = MeshShape.Meets(ToNumerics(from), ToNumerics(to), ToNumerics(centre), ToNumerics(half), margin);
            if (hit == null && camera != null)
            {
                var seen = SeenOnScreen.AtDepthOf(ToNumerics(camera.transform.position),
                    ToNumerics(camera.transform.forward), ToNumerics(centre), ToNumerics(to));
                if (seen != null)
                {
                    centre = ToUnity(seen.Value.Where);
                    scale = seen.Value.Scale;
                    hit = MeshShape.Meets(ToNumerics(from), ToNumerics(to), ToNumerics(centre),
                        ToNumerics(half * scale), margin);
                }
            }
            if (hit == null) return false;

            var entry = ToUnity(hit.Value.Entry);
            foreach (var leg in Sweep.SightLegs(ToNumerics(from), hit.Value.Entry, ToNumerics(centre)))
            {
                var blocker = MineSensor.Blocker(ToUnity(leg.From), ToUnity(leg.To), orb.Whole, flying);
                if (blocker == null) continue;
                if (tellMisses != null) Miss(orb, tellMisses, $"blocked by {blocker}", Vector3.Distance(entry, centre));
                return false;
            }

            impact = entry;
            normal = ToUnity(hit.Value.Normal);
            // Back from where it was seen to where the surface really is.
            orb.StruckAt3D = scale == 1f || camera == null
                ? entry
                : camera.transform.position + (entry - camera.transform.position) / scale;
            orb.StruckMesh = model.transform;
            return true;
        }

        private static void Miss(Orb orb, string what, string why, float distance)
        {
            if (!Notes.ShouldLog($"miss:{what}:{why}", Time.realtimeSinceStartup, out _)) return;
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB miss {0} vs {1}: {2} at {3:F2} (hit radius {4:F2})",
                what, Name(orb), why, distance, orb.Radius));
        }

        // What moves when the orb moves, for things that stick to it.
        private static Transform MovingPart(Orb orb)
        {
            if (orb.StruckMesh != null) return orb.StruckMesh;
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
                var greeter = field == null ? null : field.greeterRef;
                var orb = greeter == null ? PlainOrb(found) : GreetersOrb(found, greeter);
                Orbs[id] = orb;
                Describe(orb);
            }
            // A Greeter asleep or switched off may keep its orb inactive, where the search above cannot see it.
            foreach (var greeter in Object.FindObjectsOfType<global::Greeter>())
            {
                var script = greeter.GetComponentInChildren<global::ChantSuppressor>(true);
                if (script == null)
                {
                    if (Notes.ShouldLog("noorb:" + greeter.GetInstanceID(), Time.realtimeSinceStartup, out _))
                        Probe.Note($"ORB {greeter.gameObject.name}: a Greeter with no orb to be found");
                    continue;
                }
                var id = script.GetInstanceID();
                if (Orbs.ContainsKey(id)) continue;
                var orb = GreetersOrb(script, greeter);
                Orbs[id] = orb;
                Probe.Note($"ORB {greeter.gameObject.name}: found through the Greeter (orb active: {script.gameObject.activeInHierarchy})");
                Describe(orb);
            }
        }

        private static Orb PlainOrb(global::ChantSuppressor script)
        {
            var orb = new Orb { It = script, Whole = WholeOf(script.transform) };
            // One shaped part for each solid mesh, so that a throw touches the orb where it is seen to.
            foreach (var mesh in Meshes(orb.Whole).Where(mesh => IsSolid(mesh) && !OfAScanner(mesh)))
                AddPart(orb, new[] { mesh }, shaped: true);
            if (orb.Parts.Count == 0) AddPart(orb, Meshes(orb.Whole));
            return Finished(orb);
        }

        private static bool IsSolid(Renderer mesh)
        {
            var size = mesh.bounds.size;
            return OrbRules.IsSolidPiece(mesh.gameObject.name, size.x, size.y, size.z);
        }

        // Its middle and size, from all its pieces together.
        private static Orb Finished(Orb orb)
        {
            orb.Body = orb.Parts.SelectMany(part => part.Models).ToArray();
            var size = 0f;
            if (TryBounds(orb.Body, out var bounds))
                size = Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z));
            orb.BodyRadius = Mathf.Max(SmallestOrbRadius, MineRules.HitRadius(size));
            return orb;
        }

        // The orb a Greeter carries is what the player sees as a plain zapper. It can be hit on the orb and on the
        // Greeter's body, and destroying it takes the whole Greeter. The light it casts is not something to hit.
        private static Orb GreetersOrb(global::ChantSuppressor script, global::Greeter greeter)
        {
            var orb = new Orb { It = script, Greeter = greeter, Whole = greeter.transform };
            orb.Heat = greeter.GetComponentInChildren<global::HeatSensor>(true);
            var beam = greeter.lightBeamTransform;
            var own = Meshes(script.transform);
            var body = Meshes(greeter.transform)
                .Where(m => !m.transform.IsChildOf(script.transform) && (beam == null || !m.transform.IsChildOf(beam)))
                .ToArray();
            // One shaped part for each mesh: a single ball around the whole body reached a metre or two past it.
            foreach (var mesh in own.Concat(body).Where(IsSolid)) AddPart(orb, new[] { mesh }, shaped: true);
            if (orb.Parts.Count == 0) AddPart(orb, own);
            return Finished(orb);
        }

        private static void AddPart(Orb orb, Renderer[] models, bool shaped = false)
        {
            var size = 0f;
            if (TryBounds(models, out var bounds))
                size = Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z));
            orb.Parts.Add((models, Mathf.Max(SmallestOrbRadius, MineRules.HitRadius(size)), shaped));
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
        private static void Describe(Orb orb)
        {
            var centre = Centre(orb);
            var parts = string.Join(", ", Enumerable.Range(0, orb.Parts.Count).Select(part => string.Format(
                CultureInfo.InvariantCulture, "{0} meshes, radius {1:F2}, {2:F2} from the script", orb.Parts[part].Models.Length,
                orb.Parts[part].Radius, Vector3.Distance(CentreOf(orb, part), orb.It.transform.position))));
            var at = orb.It.transform.position;
            Probe.Note(string.Format(CultureInfo.InvariantCulture,
                "ORB found {0}: kind {1}{2}, script on {3}, whole {4}, at ({5:F1},{6:F1},{7:F1}), parts [{8}]",
                Name(orb), orb.It.GetIl2CppType().Name, orb.Greeter == null ? "" : " of " + orb.Greeter.gameObject.name,
                Path(orb.It.transform), orb.Whole.name, at.x, at.y, at.z, parts));
            if (orb.Greeter == null)
            {
                Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB {0} pieces: {1}", Name(orb), string.Join(", ",
                    orb.Parts.Where(part => part.Shaped).Take(30).Select(part => string.Format(CultureInfo.InvariantCulture,
                        "{0} {1:F2}x{2:F2}x{3:F2}", part.Models[0].gameObject.name, part.Models[0].bounds.size.x,
                        part.Models[0].bounds.size.y, part.Models[0].bounds.size.z)))));
                return;
            }
            var body = orb.Greeter.GetComponent<CharacterController>();
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "ORB {0} pieces: {1}; the game's own body {2}",
                orb.Greeter.gameObject.name,
                string.Join(", ", orb.Parts.Where(part => part.Shaped).Select(part => string.Format(
                    CultureInfo.InvariantCulture, "{0} {1:F2}x{2:F2}x{3:F2}", part.Models[0].gameObject.name,
                    part.Models[0].bounds.size.x, part.Models[0].bounds.size.y, part.Models[0].bounds.size.z))),
                body == null ? "none" : string.Format(CultureInfo.InvariantCulture, "radius {0:F2} height {1:F2}",
                    body.radius, body.height)));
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
            => TryBounds(orb.Body, out var bounds) ? bounds.center : orb.It.transform.position;

        private static Vector3 CentreOf(Orb orb, int part)
            => TryBounds(orb.Parts[part].Models, out var bounds) ? bounds.center : orb.It.transform.position;

        private static string Name(Orb orb) => orb.It == null ? "(gone)" : orb.It.gameObject.name;

        private static NumericsVector ToNumerics(Vector3 v) => new NumericsVector(v.x, v.y, v.z);

        private static Vector3 ToUnity(NumericsVector v) => new Vector3(v.X, v.Y, v.Z);
    }
}
