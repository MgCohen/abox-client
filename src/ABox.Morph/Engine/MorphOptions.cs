namespace ABox.Morph;

public sealed class MorphOptions
{
    private readonly Dictionary<string, TransitionDefinition> _transitions;
    private readonly Dictionary<MorphMaterial, HashSet<string>> _materialStyles;

    public MorphOptions(IEnumerable<TransitionDefinition> transitions, IEnumerable<MaterialCatalogEntry> materials)
    {
        _transitions = transitions.ToDictionary(t => t.Name);
        _materialStyles = materials.ToDictionary(m => m.Material, m => m.Styles.ToHashSet());
    }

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

    /// <summary>
    /// Resolves the transition (tempo + choreography) for a (material, style) pair: a per-material
    /// override registered under <see cref="MorphMaterialExtensions.TransitionKey"/> wins, otherwise
    /// the style default (<see cref="Resolve(string)"/>). Most materials register no override, so the
    /// common path falls straight through to the style default — which is why timing stayed identical
    /// when surfaces moved to material-aware resolution (proposal §7.1). Fails loud if neither exists.
    /// </summary>
    public TransitionDefinition Resolve(MorphMaterial material, string style)
    {
        if (_transitions.TryGetValue(material.TransitionKey(style), out var perMaterial))
            return perMaterial;

        return Resolve(style);
    }

    /// <summary>
    /// Asserts that <paramref name="material"/> offers <paramref name="style"/>, throwing if not —
    /// the same fail-loud contract as <see cref="Resolve"/>. The (material × style) grid is sparse
    /// (e.g. Glass offers no Inset), so a surface validates its pair against the catalog at render.
    /// </summary>
    public void EnsureStyle(MorphMaterial material, string style)
    {
        if (_materialStyles.TryGetValue(material, out var styles) && styles.Contains(style))
            return;

        throw new InvalidOperationException(
            $"The '{material}' material does not offer the '{style}' style. " +
            $"A material registers the styles it offers with AddMaterial(...).");
    }
}
