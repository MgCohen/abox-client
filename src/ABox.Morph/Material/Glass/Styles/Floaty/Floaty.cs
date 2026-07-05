namespace ABox.Morph;

public static partial class Glass
{
    // Glass states its OWN tempo: a touch slower with a calm ease-out — the frost settling in — where
    // neu springs up with a bevel overshoot. Shares neu's stagger/scatter so a mixed screen stays in step.
    private static readonly TransitionDefinition FloatyMotion = new(
        ExitMs: 440, EnterMs: 660,
        DepthStep: 250, ScatterMax: 200,
        ExitEase: "cubic-bezier(0.52, 0, 0.74, 0.25)",
        EnterEase: "cubic-bezier(0.22, 0.61, 0.36, 1)");

    /// <summary>A floating frosted pane — translucent fill, backdrop blur, bright rim, soft drop shadow.</summary>
    public static readonly MorphStyle Floaty = new(MorphMaterial.Glass, "floaty", "glass-floaty", FloatyMotion);
}
