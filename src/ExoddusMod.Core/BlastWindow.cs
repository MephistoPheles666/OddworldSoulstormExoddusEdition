using System.Collections.Generic;
using System.Numerics;

namespace ExoddusMod.Core
{
    /// <summary>
    /// For a short while after an explosion, the blast would blow away or break whatever is near it. A smoke bomb in
    /// reach is held back until the window is over, so that its smoke is not blown away at once.
    /// </summary>
    public sealed class BlastWindow
    {
        public const float Reach = 8f;
        public const float Seconds = 0.5f;
        private readonly List<(Vector3 At, float Until)> _blasts = new List<(Vector3, float)>();

        public void Record(Vector3 at, float now)
        {
            _blasts.RemoveAll(blast => blast.Until < now);
            _blasts.Add((at, now + Seconds));
        }

        public bool Active(Vector3 near, float now)
        {
            foreach (var blast in _blasts)
                if (blast.Until >= now && Vector3.Distance(blast.At, near) <= Reach)
                    return true;
            return false;
        }
    }
}
