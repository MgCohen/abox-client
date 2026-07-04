namespace ABox.Morph;

/// <summary>
/// Runtime knobs for the Morph engine — timing budgets and the reduced-motion flag. Surface look and
/// motion no longer live here: a <see cref="MorphStyle"/> token carries its own transition, so there
/// is no transition registry or (material × style) catalog to resolve against.
/// </summary>
public sealed class MorphOptions
{
    public int LoadTimeout { get; set; } = 10_000;
    public int SwapDelay { get; set; }
    public bool ReducedMotion { get; set; }

    // MorphLayout: how long a survivor takes to glide from its old box to its new one, and
    // the easing of that glide. Geometry movement is per-element, not tied to a surface
    // style — enter/leave appearance still uses each style's own --enter-dur/--exit-dur.
    public int LayoutMs { get; set; } = 440;
    public string LayoutEase { get; set; } = "cubic-bezier(0.4, 0, 0.2, 1)";

    // MorphSequence: the default auto-chain cadence (ms) — how long a storyboard step "holds"
    // before the next one starts, when the step sets no explicit Hold. Roughly a style's EnterMs,
    // so "then" reads as "after the previous step has finished". Per-step Hold overrides it.
    public int SequenceStepMs { get; set; } = 500;
}
