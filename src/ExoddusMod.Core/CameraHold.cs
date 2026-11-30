namespace ExoddusMod.Core
{
    /// <summary>When the camera stays where it was as Abe started to chant.</summary>
    public static class CameraHold
    {
        // The ball runs every frame while it is on its way. This long without it means it is gone.
        public const int BallGoneAfterFrames = 120;

        public static bool ShouldHold(bool holdingDistantSlig, bool attempting, int framesSinceBallRan)
            => holdingDistantSlig || (attempting && framesSinceBallRan <= BallGoneAfterFrames);
    }
}
