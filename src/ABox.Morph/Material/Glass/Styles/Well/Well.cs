namespace ABox.Morph;

public static partial class Glass
{
    // The frosted floor rides the shared Aperture, so it takes the aperture tempo.
    private static readonly TransitionDefinition WellMotion = new(
        ExitMs: 700, EnterMs: 1100,
        DepthStep: 0, ScatterMax: 0);

    /// <summary>A frosted cut-out floor — the aperture floor itself becomes a recessed translucent glass
    /// well. Opts into the shared <see cref="MorphStructure.Aperture"/> structure and skins its floor + ring.</summary>
    public static readonly MorphStyle Well = new(MorphMaterial.Glass, "well", "glass-well", WellMotion, MorphStructure.Aperture);
}
