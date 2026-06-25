using DocRender.Blocks;

namespace DocRender.Rendering;

/// <summary>
/// The static, hand-authored map from a block <c>type</c> to its render component — the crux of
/// the model. We wrote one render per block type at build time (reading the catalog); at runtime
/// we just look the type up here. Several prose types share <see cref="ProseBlock"/> on purpose.
/// A type with no entry falls back to <see cref="UnknownBlock"/> so the view degrades, never crashes.
/// </summary>
public static class BlockRegistry
{
    private static readonly Dictionary<string, Type> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        // Singular prose blocks → one shared render.
        ["summary"] = typeof(ProseBlock),
        ["context"] = typeof(ProseBlock),
        ["expected-result"] = typeof(ProseBlock),
        ["analysis"] = typeof(ProseBlock),
        ["outcome"] = typeof(ProseBlock),
        ["verification"] = typeof(ProseBlock),

        // Plain titled-member collections → one shared render.
        ["scope"] = typeof(CollectionBlock),
        ["decision"] = typeof(CollectionBlock),
        ["question"] = typeof(CollectionBlock),

        // Collections with a distinct member presentation → dedicated renders.
        ["phase"] = typeof(PhaseBlock),
        ["open-question"] = typeof(OpenQuestionBlock),
        ["quotation"] = typeof(QuotationBlock),
    };

    public static Type Resolve(string type) =>
        Map.TryGetValue(type, out var component) ? component : typeof(UnknownBlock);

    public static bool Has(string type) => Map.ContainsKey(type);
}
