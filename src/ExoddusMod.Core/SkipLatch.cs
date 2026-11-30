using System.Collections.Generic;

namespace ExoddusMod.Core
{
    /// <summary>
    /// One press skips one scene. A scene that begins while the skip key is already held stays closed until the
    /// key has been released.
    /// </summary>
    public sealed class SkipLatch
    {
        private readonly Dictionary<string, bool> _waitingForRelease = new Dictionary<string, bool>();

        public bool MayOpen(string scene, bool skipKeyDown)
        {
            if (!_waitingForRelease.TryGetValue(scene, out var waiting)) waiting = skipKeyDown;
            if (!skipKeyDown) waiting = false;
            _waitingForRelease[scene] = waiting;
            return !waiting;
        }

        /// <summary>After a skip: whatever else is running needs the key released first.</summary>
        public void BlockAllUntilRelease()
        {
            foreach (var scene in new List<string>(_waitingForRelease.Keys)) _waitingForRelease[scene] = true;
        }

        /// <summary>The scene is over; if it runs again it is a new scene.</summary>
        public void Forget(string scene) => _waitingForRelease.Remove(scene);
    }
}
