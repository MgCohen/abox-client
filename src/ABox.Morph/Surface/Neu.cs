namespace ABox.Morph;

/// <summary>
/// The <b>Neumorphic</b> material's style namespace — soft extruded/recessed surfaces lit by a dual
/// shadow pair. The default material; its styles are what every Morph surface rendered before a
/// second material existed. Neu owns three styles: <see cref="Raised"/>, <see cref="Inset"/>, and the
/// structural <see cref="Cutout"/>.
/// </summary>
/// <remarks>
/// Each token carries its own <see cref="TransitionDefinition"/>: raised and inset share the bevel
/// tempo (a springy lift), the cut-out has its own slower aperture tempo. The looks live in the
/// co-located cell CSS (<c>Styles/Raised/raised.css</c> etc.), keyed by each token's
/// <see cref="MorphStyle.CellClass"/>.
/// </remarks>
public static class Neu
{
    // Raised and inset share one tempo: a springy lift with an overshoot on enter. DepthStep/ScatterMax
    // drive the per-item depth cascade + scatter the engine reads off the injected vars.
    private static readonly TransitionDefinition BevelMotion = new(
        Name: "neu-bevel",
        ExitMs: 440, EnterMs: 500,
        DepthStep: 250, ScatterMax: 200,
        ExitEase: "cubic-bezier(0.52, 0, 0.74, 0.25)",
        EnterEase: "cubic-bezier(0.34, 1.25, 0.64, 1)");

    // The cut-out irises open/closed — a slower motion with no depth stagger (the aperture is the show).
    private static readonly TransitionDefinition ApertureMotion = new(
        Name: "neu-aperture",
        ExitMs: 700, EnterMs: 1100,
        DepthStep: 0, ScatterMax: 0);

    /// <summary>A panel extruded off the floor — the default surface look.</summary>
    public static readonly MorphStyle Raised = new(MorphMaterial.Neumorphic, "raised", "neu-raised", BevelMotion);

    /// <summary>A well pressed into the floor.</summary>
    public static readonly MorphStyle Inset = new(MorphMaterial.Neumorphic, "inset", "neu-inset", BevelMotion);

    /// <summary>A cut-out floor: a dark aperture that irises open, with a beveled ring lip.</summary>
    public static readonly MorphStyle Cutout = new(MorphMaterial.Neumorphic, "cutout", "neu-cutout", ApertureMotion, MorphStructure.Cutout);
}
