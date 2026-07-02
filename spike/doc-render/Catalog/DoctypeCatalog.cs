namespace DocRender.Catalog;

/// <summary>
/// Per-doctype knowledge an envelope render needs: the human label, the <c>required</c> block set (for
/// completeness checks), and the doc-level <c>status</c> enum + default. Derived by <see cref="LoadFrom"/>
/// from the parsed <see cref="DocCatalog"/> (the ABox.Api package) rather than hand-transcribed — the
/// catalog is the single source of truth.
/// </summary>
public sealed record DoctypeSpec(
    string Type,
    string Label,
    IReadOnlyList<string> Required,
    IReadOnlyList<string> StatusValues,
    string StatusDefault);

public static class DoctypeCatalog
{
    private static Dictionary<string, DoctypeSpec> _specs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Build a <see cref="DoctypeSpec"/> per catalog doctype. Call once at startup, before any
    /// envelope renders. The label is title-cased from the <c>docType</c> (the catalog carries no human
    /// label); status enum/default come from the doctype's <c>status</c> attr when present.</summary>
    public static void LoadFrom(DocCatalog catalog)
    {
        var specs = new Dictionary<string, DoctypeSpec>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in catalog.Doctypes.Values)
        {
            var status = d.Attrs.GetValueOrDefault("status");
            var statusValues = status?.Enum ?? [];
            var statusDefault = status?.Default ?? statusValues.FirstOrDefault() ?? "";
            specs[d.DocType] = new DoctypeSpec(
                Type: d.DocType,
                Label: TitleCase(d.DocType),
                Required: d.Required,
                StatusValues: statusValues,
                StatusDefault: statusDefault);
        }
        _specs = specs;
    }

    /// <summary>The spec for <paramref name="docType"/>, or null if the catalog has no such doctype
    /// (the envelope tier degrades to the generic doc for an unknown type).</summary>
    public static DoctypeSpec? Get(string docType) => _specs.GetValueOrDefault(docType);

    /// <summary>"feature-plan" → "Feature Plan"; "research" → "Research".</summary>
    private static string TitleCase(string docType) =>
        string.Join(' ', docType.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));
}
