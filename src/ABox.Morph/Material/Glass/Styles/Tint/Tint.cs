namespace ABox.Morph;

public static partial class Glass
{
    // Tint shares floaty's calm frost tempo today — its own copy, free to diverge.
    private static readonly TransitionDefinition TintMotion = new(
        ExitMs: 440, EnterMs: 660,
        DepthStep: 250, ScatterMax: 200,
        ExitEase: "cubic-bezier(0.52, 0, 0.74, 0.25)",
        EnterEase: "cubic-bezier(0.22, 0.61, 0.36, 1)");

    /// <summary>An accent-tinted glass pane — clearer and thinner than Floaty, with a diagonal sheen and an
    /// inner accent glow instead of a drop shadow, so it sits flush rather than floating.</summary>
    public static readonly MorphStyle Tint = new(MorphMaterial.Glass, "tint", "glass-tint", TintMotion);
}
