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

        public const float FireSize = 0.35f;         // of the game fire that is copied onto a burning orb
        public const float PopSize = 0.3f;           // of an explosion, for a stun mine popping on the surface

        /// <summary>Only the gun of a slig the player has possessed harms an orb.</summary>
        public static bool GunfireHarms(bool firedBySlig, bool thatSligIsPossessed)
            => firedBySlig && thatSligIsPossessed;

        /// <summary>What the game's own breaking would spill onto the floor below: on an orb it just vanishes.</summary>
        public static bool SwallowedByOrb(string item) => item == "BrewBottle" || item == "WaterBottle" || item == "Brewnade";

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

        public static float ShareOf(string item) => Needed.TryGetValue(item, out var count) ? 1f / count : 0f;

        public static float FlameShare(float seconds) => seconds / FlameSeconds;

        /// <summary>Does it break when it strikes the orb? The rest bounce off; the sticky one sticks.</summary>
        public static bool BreaksOnIt(string item)
            => item == "BrewBottle" || item == "WaterBottle" || (IsThrownExplosive(item) && item != "StickyFizzyPow");

        public static bool SetsItOnFire(string item) => item == "Brewnade";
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
