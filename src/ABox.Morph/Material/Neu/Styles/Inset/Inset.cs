namespace ABox.Morph;

public static partial class Neu
{
    // Inset shares raised's springy bevel tempo today — its own copy, free to diverge.
    private static readonly TransitionDefinition InsetMotion = new(
        ExitMs: 440, EnterMs: 500,
        DepthStep: 250, ScatterMax: 200,
        ExitEase: "cubic-bezier(0.52, 0, 0.74, 0.25)",
        EnterEase: "cubic-bezier(0.34, 1.25, 0.64, 1)");

    /// <summary>A well pressed into the floor.</summary>
    public static readonly MorphStyle Inset = new(MorphMaterial.Neumorphic, "inset", "neu-inset", InsetMotion);
}
