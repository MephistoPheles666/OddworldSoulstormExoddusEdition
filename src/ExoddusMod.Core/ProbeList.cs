using System;
using System.Collections.Generic;

namespace ExoddusMod.Core
{
    public sealed record ProbeTarget(string TypeName, string MethodName);

    public static class ProbeList
    {
        /// <summary>The name as written, then with trailing dots turned into '+' (reflection's nested-type form).</summary>
        public static IEnumerable<string> TypeNameCandidates(string typeName)
        {
            yield return typeName;
            var chars = typeName.ToCharArray();
            for (var i = chars.Length - 1; i >= 0; i--)
            {
                if (chars[i] != '.') continue;
                chars[i] = '+';
                yield return new string(chars);
            }
        }

        /// <summary>One "Type.Method" per line; blank and '#' lines are skipped. Splits at the last dot.</summary>
        public static IReadOnlyList<ProbeTarget> Parse(IEnumerable<string> lines, Action<string> warn)
        {
            var targets = new List<ProbeTarget>();
            var seen = new HashSet<ProbeTarget>();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                var dot = line.LastIndexOf('.');
                if (dot <= 0 || dot == line.Length - 1)
                {
                    warn($"Ignored probe line (expected Type.Method): {line}");
                    continue;
                }

                var target = new ProbeTarget(line.Substring(0, dot), line.Substring(dot + 1));
                if (seen.Add(target)) targets.Add(target);
            }
            return targets;
        }
    }
}
