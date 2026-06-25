namespace DocRender.Catalog;

/// <summary>
/// Build-time transcription of <c>doc-catalog.json</c>'s <c>doctypes</c> — the bits a doctype
/// envelope render needs: the human label, the <c>required</c> block set (for completeness checks),
/// and the doc-level <c>status</c> enum + default. Like <see cref="BlockCatalog"/>, this is encoded
/// as code rather than deserialized at runtime. Keep in sync with the catalog's <c>doctypes[*]</c>.
/// </summary>
public sealed record DoctypeSpec(
    string Type,
    string Label,
    IReadOnlyList<string> Required,
    IReadOnlyList<string> StatusValues,
    string StatusDefault);

public static class DoctypeCatalog
{
    // doctypes["feature-plan"]: required ⊂ blocks; attrs.status enum [draft, approved] default draft.
    public static readonly DoctypeSpec FeaturePlan = new(
        Type: "feature-plan",
        Label: "Feature Plan",
        Required: ["summary", "phase", "verification"],
        StatusValues: ["draft", "approved"],
        StatusDefault: "draft");

    // doctypes["research"]: required ⊂ blocks; attrs.status enum [draft, final] default draft.
    public static readonly DoctypeSpec Research = new(
        Type: "research",
        Label: "Research",
        Required: ["summary", "question", "outcome"],
        StatusValues: ["draft", "final"],
        StatusDefault: "draft");
}
