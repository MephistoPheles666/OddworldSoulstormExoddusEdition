using System.Collections.Generic;

namespace ExoddusMod.Core
{
    /// <summary>
    /// Turns a "hold to confirm" timer into a tap. The timer is only completed for a press that began after the
    /// window was up: the key has to be seen released on two frames first, because a window that appears under a
    /// held key also reads "not holding" on its very first frame. A window that was not updated on the previous
    /// frame is a new window.
    /// </summary>
    public sealed class TapToComplete
    {
        private const int ReleasedFramesNeeded = 2;

        private readonly Dictionary<string, (int Released, int Frame)> _windows =
            new Dictionary<string, (int, int)>();

        public bool ShouldComplete(string window, bool holding, int frame)
        {
            var released = _windows.TryGetValue(window, out var seen) && frame - seen.Frame <= 1 ? seen.Released : 0;
            if (holding)
            {
                var complete = released >= ReleasedFramesNeeded;
                _windows[window] = (complete ? released : 0, frame);
                return complete;
            }

            _windows[window] = (released + 1, frame);
            return false;
        }
    }
}
