namespace ABox.Morph;

/// <summary>
/// The <b>Glass</b> material's style namespace — translucent, backdrop-blurred frosted panes. Glass
/// owns its own honest style vocabulary, disjoint from neu's: <see cref="Floaty"/> (a floating frosted
/// pane) and <see cref="Well"/> (a frosted cut-out floor). There is no glass "raised" or "inset" — a
/// style only exists if the material actually offers it, so a glass inset is unrepresentable rather
/// than a runtime throw.
/// </summary>
/// <remarks>
/// Glass reads as glass only over texture (a cut-out floor, gradient, image): over a flat fill the
/// backdrop blur has nothing to bite on. Its looks + motion (opacity + blur + settle-scale, not neu's
/// <c>--neu-lift</c> bevel) live in <c>Material/Glass/mat-glass.css</c>, keyed by each token's cell class. The
/// tempo mirrors neu's so choreography (stagger/scatter) stays in step; only the keyframes differ.
/// </remarks>
public static class Glass
{
    // Glass shares neu's choreography (stagger/scatter) so a mixed screen stays in step, but states its
    // OWN tempo: it enters a touch slower with a calm ease-out — the frost settling in — where neu
    // springs up with a bevel overshoot. A style carrying its own tempo is the point of the per-material
    // model: no external override, the token says how it moves.
    private static readonly TransitionDefinition FrostMotion = new(
        ExitMs: 440, EnterMs: 660,
        DepthStep: 250, ScatterMax: 200,
        ExitEase: "cubic-bezier(0.52, 0, 0.74, 0.25)",
        EnterEase: "cubic-bezier(0.22, 0.61, 0.36, 1)");

    // The frosted floor rides the shared cut-out aperture, so it takes the aperture tempo.
    private static readonly TransitionDefinition ApertureMotion = new(
        ExitMs: 700, EnterMs: 1100,
        DepthStep: 0, ScatterMax: 0);

    /// <summary>A floating frosted pane — translucent fill, backdrop blur, bright rim, soft drop shadow.</summary>
    public static readonly MorphStyle Floaty = new(MorphMaterial.Glass, "floaty", "glass-floaty", FrostMotion);

    /// <summary>An accent-tinted glass pane — clearer and thinner than Floaty, with a diagonal sheen and an
    /// inner accent glow instead of a drop shadow, so it sits flush rather than floating.</summary>
    public static readonly MorphStyle Tint = new(MorphMaterial.Glass, "tint", "glass-tint", FrostMotion);

    /// <summary>A frosted cut-out floor — the aperture floor itself becomes a recessed translucent glass well.</summary>
    public static readonly MorphStyle Well = new(MorphMaterial.Glass, "well", "glass-well", ApertureMotion, MorphStructure.Cutout);
}
