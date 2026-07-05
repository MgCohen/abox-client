namespace ABox.Morph;

public static partial class Neu
{
    // A springy lift with an overshoot on enter. DepthStep/ScatterMax drive the per-item depth
    // cascade + scatter the engine reads off the injected vars.
    private static readonly TransitionDefinition RaisedMotion = new(
        ExitMs: 440, EnterMs: 500,
        DepthStep: 250, ScatterMax: 200,
        ExitEase: "cubic-bezier(0.52, 0, 0.74, 0.25)",
        EnterEase: "cubic-bezier(0.34, 1.25, 0.64, 1)");

    /// <summary>A panel extruded off the floor — the default surface look.</summary>
    public static readonly MorphStyle Raised = new(MorphMaterial.Neumorphic, "raised", "neu-raised", RaisedMotion);
}
