using System;

namespace ExoddusMod.Core
{
    public enum BrewFartPhase { Empty, Drinking, Farting, Waiting, Controlled }

    /// <summary>One consumed bottle produces one cloud. Reset never counts as a detonation.</summary>
    public sealed class BrewFartCycle
    {
        public const float DrinkSeconds = 2.4f;
        public const float WaitingSeconds = 20f;
        public const float ControlSeconds = 30f;
        public BrewFartPhase Phase { get; private set; }
        public float Elapsed { get; private set; }
        public bool Busy => Phase != BrewFartPhase.Empty;
        public bool Expired => (Phase == BrewFartPhase.Waiting && Elapsed >= WaitingSeconds)
            || (Phase == BrewFartPhase.Controlled && Elapsed >= ControlSeconds);

        public bool Drink(bool canAct, int bottles)
        {
            if (Busy || !canAct || bottles < 1) return false;
            Change(BrewFartPhase.Drinking);
            return true;
        }
        public void Advance(float seconds) => Elapsed += Math.Max(0f, seconds);
        public bool FinishDrink()
        {
            if (Phase != BrewFartPhase.Drinking || Elapsed < DrinkSeconds) return false;
            Change(BrewFartPhase.Farting);
            return true;
        }
        public bool ReleaseCloud()
        {
            if (Phase != BrewFartPhase.Farting) return false;
            Change(BrewFartPhase.Waiting);
            return true;
        }
        public bool Possess()
        {
            if (Phase != BrewFartPhase.Waiting || Expired) return false;
            Change(BrewFartPhase.Controlled);
            return true;
        }
        public bool Detonate()
        {
            if (Phase != BrewFartPhase.Controlled) return false;
            Reset();
            return true;
        }
        public void Reset() => Change(BrewFartPhase.Empty);
        private void Change(BrewFartPhase phase) { Phase = phase; Elapsed = 0f; }
    }
}
