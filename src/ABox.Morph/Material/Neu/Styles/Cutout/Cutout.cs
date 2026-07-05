namespace ABox.Morph;

public static partial class Neu
{
    // The iris opens/closes — a slower motion with no depth stagger (the aperture is the show).
    private static readonly TransitionDefinition CutoutMotion = new(
        ExitMs: 700, EnterMs: 1100,
        DepthStep: 0, ScatterMax: 0);

    /// <summary>A cut-out floor: a dark aperture that irises open, with a beveled ring lip. Opts into
    /// the shared <see cref="MorphStructure.Aperture"/> structure and skins its floor + ring.</summary>
    public static readonly MorphStyle Cutout = new(MorphMaterial.Neumorphic, "cutout", "neu-cutout", CutoutMotion, MorphStructure.Aperture);
}
