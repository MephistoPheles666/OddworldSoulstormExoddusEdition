using System;
using System.Collections.Generic;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>No exception from a hook may reach the game. Logs the first few per feature.</summary>
    internal static class Guard
    {
        private const int LoggedPerFeature = 5;
        private static readonly Dictionary<string, int> Failures = new Dictionary<string, int>();

        public static void Run(string feature, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                try
                {
                    lock (Failures)
                    {
                        Failures.TryGetValue(feature, out var count);
                        if (count >= LoggedPerFeature) return;
                        Failures[feature] = count + 1;
                    }
                    Probe.Note($"FEATURE ERROR {feature}: {e.GetType().Name}: {e.Message}");
                }
                catch
                {
                    // Logging must not take the game down either.
                }
            }
        }
    }
}
