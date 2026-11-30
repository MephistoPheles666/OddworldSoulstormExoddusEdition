namespace ExoddusMod.Core
{
    /// <summary>
    /// Throttle key for a probe line. Drops world positions and instance numbers so that moving objects do not
    /// flood the log, but keeps who is involved so that a rare receiver is not swallowed by a common one.
    /// </summary>
    public static class ProbeKey
    {
        public static string For(string method, int parameterCount, string instance, string firstArgument)
            => $"{method}/{parameterCount}|{Kind(instance)}|{Kind(firstArgument)}";

        private static string Kind(string description)
        {
            var at = description.IndexOf("@(", System.StringComparison.Ordinal);
            var name = at < 0 ? description : description.Substring(0, at);

            // "Greeter (3)" -> "Greeter"
            var open = name.LastIndexOf(" (", System.StringComparison.Ordinal);
            if (open > 0 && name.EndsWith(")") && int.TryParse(name.Substring(open + 2, name.Length - open - 3), out _))
                name = name.Substring(0, open);
            return name;
        }
    }
}
