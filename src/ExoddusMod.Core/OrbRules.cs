#nullable enable
using System.Collections.Generic;

namespace ExoddusMod.Core
{
    /// <summary>
    /// What it takes to destroy a zapper orb, in the owner's numbers. Each thing does a share of the whole, so
    /// different explosives add up. Items go by the names of the game's item list.
    /// </summary>
    public static class OrbRules
    {
        public const float BlastShare = 1f;          // one explosion that was not thrown: a mine, a barrel
        public const float FlameSeconds = 3f;        // of flamethrower, all together
        public const float BurningSeconds = 120f;    // how long it stays alight after a brewnade

        public const float BrewBurnSeconds = 60f;    // brew coat set alight by a flare: this long, then it blows up
        public const float FireSize = 0.35f;         // of the game fire that is copied onto a burning orb
        public const float PopSize = 0.3f;           // of an explosion, for a stun mine popping on the surface

        /// <summary>Only the gun of a slig the player has possessed harms an orb.</summary>
        public static bool GunfireHarms(bool firedBySlig, bool thatSligIsPossessed)
            => firedBySlig && thatSligIsPossessed;

        /// <summary>What the game's own breaking would spill onto the floor below: on an orb it just vanishes.</summary>
        public static bool SwallowedByOrb(string item) => item == "BrewBottle" || item == "WaterBottle" || item == "Brewnade";

        /// <summary>
        /// Is a mesh of an orb or a Greeter a solid piece of it? Its light is a flat sheet (it once stopped throws like a
        /// wall) and its shadow a flat blob; neither is struck.
        /// </summary>
        public static bool IsSolidPiece(string name, float x, float y, float z)
        {
            if (name.Contains("Blob") || name.Contains("Shadow") || name.Contains("code ref")) return false;
            var sizes = new[] { x, y, z };
            System.Array.Sort(sizes);
            var largest = sizes[2];
            var middle = sizes[1];
            var thinnest = sizes[0];
            return largest > 0.05f && middle <= 2.2f && thinnest >= 0.15f * largest;
        }

        /// <summary>
        /// Items whose striking an orb or a Greeter must be handled by the mod even when the game's own collision got
        /// there first: they explode, spill, coat or light. The rest bounce, as the game has them bounce.
        /// </summary>
        public static bool NeedsTheModsHandling(string item) => IsThrownExplosive(item) || SwallowedByOrb(item) || item == "Flare";

        public static bool PopsOnContact(string item) => item == "StunMine" || item == "StunMinePlus";

        public const int MagazinesOfGunfire = 2;     // it is made of steel
        public const int UsualMagazine = 30;         // for a gun that does not say how much it holds

        /// <summary>The share of one bullet, from the size of the magazine it came out of.</summary>
        public static float ShotShare(int magazine)
            => 1f / (MagazinesOfGunfire * (magazine > 0 ? magazine : UsualMagazine));

        /// <summary>
        /// May a solid or visible thing grouped with an orb count as part of it? What does is hidden when the orb is
        /// destroyed, so anything big or far off (a floor, a lamp) rules the whole group out.
        /// </summary>
        /// <param name="away">How far its middle is from the orb.</param>
        /// <param name="halfSize">Half of its largest measure.</param>
        public static bool IsPartOfOrb(float away, float halfSize) => away <= 3f && halfSize <= 2f;

        private static readonly Dictionary<string, int> Needed = new Dictionary<string, int>
        {
            ["StunMine"] = 5,
            ["StunMinePlus"] = 2,       // the "super stun mine"
            ["Brewnade"] = 3,
            ["FizzyPop"] = 4,
            ["FizzyPow"] = 2,
            ["StickyFizzyPow"] = 2,     // sticks, and counts when it goes off
        };

        public static bool IsThrownExplosive(string item) => Needed.ContainsKey(item);

        /// <summary>A Greeter is far tougher: these many of each destroy one.</summary>
        private static readonly Dictionary<string, int> NeededForGreeter = new Dictionary<string, int>
        {
            ["StunMine"] = 6,
            ["StunMinePlus"] = 3,
            ["Brewnade"] = 6,
            ["FizzyPop"] = 8,
            ["FizzyPow"] = 4,
            ["StickyFizzyPow"] = 4,
        };

        public static float ShareOf(string item, bool greeter = false)
            => (greeter ? NeededForGreeter : Needed).TryGetValue(item, out var count) ? 1f / count : 0f;

        public const float UsualTankSeconds = 12f;     // if the game does not say how long a tank lasts
        private const float TankMargin = 0.95f;        // the first and the last drops of a tank are partly lost

        /// <summary>How long one full flamethrower tank sprays.</summary>
        public static float TankSeconds(float fuel, float burntPerSecond)
            => fuel > 0f && burntPerSecond > 0f ? fuel / burntPerSecond : UsualTankSeconds;

        /// <summary>A Greeter withstands the flames until a whole tank has been emptied onto it.</summary>
        public static float GreeterFlameShare(float seconds, float tankSeconds) => seconds / (tankSeconds * TankMargin);

        public static float FlameShare(float seconds) => seconds / FlameSeconds;

        /// <summary>Does it break when it strikes the orb? The rest bounce off; the sticky one sticks.</summary>
        public static bool BreaksOnIt(string item)
            => item == "BrewBottle" || item == "WaterBottle" || (IsThrownExplosive(item) && item != "StickyFizzyPow");

        public static bool SetsItOnFire(string item) => item == "Brewnade";
    }

    /// <summary>
    /// A brew bottle leaves an orb (or a Greeter) coated in sticky brew. A flare that strikes it afterwards sets
    /// it alight, and after a minute of burning it blows up.
    /// </summary>
    public sealed class BrewCoat
    {
        private float? _litAt;

        public bool Coated { get; private set; }
        public bool Burning => _litAt != null;

        /// <returns>True the one time the coat catches fire.</returns>
        public bool Strike(string item, float now)
        {
            if (item == "BrewBottle") Coated = true;
            if (item != "Flare" || !Coated || Burning) return false;
            _litAt = now;
            return true;
        }

        public bool BlowsUp(float now) => _litAt != null && now - _litAt.Value >= OrbRules.BrewBurnSeconds;
    }

    /// <summary>
    /// How long a Greeter has burned, from whatever set it alight. A minute of it, not necessarily in one go,
    /// blows it up.
    /// </summary>
    public sealed class FireClock
    {
        private float _burnt;
        private bool _done;

        /// <returns>True the one time the minute is full.</returns>
        public bool Add(bool burning, float seconds)
        {
            if (!burning || _done) return false;
            _burnt += seconds;
            if (_burnt < OrbRules.BrewBurnSeconds) return false;
            _done = true;
            return true;
        }

        public void Reset()
        {
            _burnt = 0f;
            _done = false;
        }
    }

    /// <summary>The harm one orb has taken so far.</summary>
    public sealed class OrbDamage
    {
        private const float Whole = 0.999f;     // sixty sixtieths are not quite one in floating point

        public float Total { get; private set; }

        /// <returns>True the one time this share destroys the orb.</returns>
        public bool Add(float share)
        {
            if (Total >= Whole) return false;
            Total += share;
            return Total >= Whole;
        }
    }

    /// <summary>A flamethrower is a stream of single drops; the orb is in flames while they keep arriving.</summary>
    public sealed class FlameClock
    {
        private const float DropLasts = 0.25f;
        private float _until = float.NegativeInfinity;

        public void DropArrived(float time) => _until = time + DropLasts;

        public bool IsBurningAt(float time) => time <= _until;
    }
}
