namespace ABox.Morph;

public sealed class MorphOptions
{
    private readonly Dictionary<string, TransitionDefinition> _transitions;

    public MorphOptions(IEnumerable<TransitionDefinition> transitions) =>
        _transitions = transitions.ToDictionary(t => t.Name);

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

    public TransitionDefinition Resolve(string name)
    {
        if (_transitions.TryGetValue(name, out var transition))
            return transition;

        throw new InvalidOperationException(
            $"No Morph transition named '{name}' is registered. A style registers it with AddTransition(...).");
    }
}
