using System;
namespace ExoddusMod.Core
{
    public static class GasLaughTiming
    {
        // The native fart animation is followed by the laugh animation. Keep the fart cue before the laugh.
        public static float Start(float fartClipSeconds) => Math.Max(0.22f, fartClipSeconds - 1f);
    }
}
