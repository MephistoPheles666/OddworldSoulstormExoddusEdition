namespace ExoddusMod.Core
{
    /// <summary>
    /// Which parts of a game effect a copy keeps. The game's scripts are always left out, so whatever only those
    /// scripts fade out must go too from a short burst, or it stays as it started: a lamp as a red glow in the air,
    /// a flash sheet as a whitish film over the picture.
    /// </summary>
    public static class EffectParts
    {
        /// <param name="lasting">A fire or a coat that stays on, as opposed to a short burst.</param>
        public static bool Keep(string type, bool lasting)
            => type == "Transform" || type == "ParticleSystem" || type == "ParticleSystemRenderer"
               || (lasting && (type == "MeshFilter" || type == "MeshRenderer" || type == "Light"));
    }
}
