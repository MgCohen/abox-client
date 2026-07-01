using DocRender.Envelopes;

namespace DocRender.Rendering;

/// <summary>
/// The doctype tier's static map: <c>docType</c> → envelope component. Same 1:1 model as
/// <see cref="BlockRegistry"/>, one level up — each doctype gets its own envelope that renders
/// doc-level chrome and wraps the block body. An unknown doctype falls back to
/// <see cref="GenericDoc"/> so the view degrades, never crashes.
/// </summary>
public static class DoctypeRegistry
{
    private static readonly Dictionary<string, Type> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["feature-plan"] = typeof(FeaturePlanDoc),
        ["research"] = typeof(ResearchDoc),
        ["guide"] = typeof(GuideDoc),
        ["rubric"] = typeof(RubricDoc),
    };

    public static Type Resolve(string docType) =>
        Map.TryGetValue(docType, out var component) ? component : typeof(GenericDoc);

    public static bool Has(string docType) => Map.ContainsKey(docType);
}
