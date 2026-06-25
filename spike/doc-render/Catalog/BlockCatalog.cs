namespace DocRender.Catalog;

/// <summary>
/// Build-time transcription of <c>doc-catalog.json</c> — the bit the parser needs to map a
/// markdown <c>##</c> header back to a block <c>type</c>. The catalog is a compile-time spec
/// (like the vendored contract DLLs): we read it now and encode what we need as code, rather
/// than shipping the JSON to be deserialized at runtime.
///
/// Two header shapes in the instances:
///   • singular block — the header is the block type's display label (<c>## Summary</c> → <c>summary</c>,
///     <c>## Expected Result</c> → <c>expected-result</c>); resolved by kebab-normalizing the header.
///   • collection block — the header is the block's <c>group</c> (<c>## Phases</c> → <c>phase</c>,
///     <c>## Open Questions</c> → <c>open-question</c>); resolved by exact group match, because the
///     group name is not a pluralization of the type.
/// </summary>
public static class BlockCatalog
{
    /// <summary>Collection <c>group</c> (the <c>##</c> header) → block <c>type</c>. From catalog <c>blocks[*].group</c>.</summary>
    private static readonly Dictionary<string, string> GroupToType = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Scope"] = "scope",
        ["Decisions"] = "decision",
        ["Phases"] = "phase",
        ["Questions"] = "question",
        ["Quotations"] = "quotation",
        ["Open Questions"] = "open-question",
    };

    /// <summary>Every singular block type in the catalog (the non-collection ones).</summary>
    private static readonly HashSet<string> SingularTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "summary", "context", "verification",
        "expected-result", "analysis", "outcome",
    };

    public readonly record struct Resolution(string Type, bool IsCollection);

    /// <summary>
    /// Resolve a <c>##</c> header to its block type. Returns null when the header matches no known
    /// block — the caller renders that as an unknown-block fallback (forward-compat: a document may
    /// use a block our build predates).
    /// </summary>
    public static Resolution? Resolve(string header)
    {
        if (GroupToType.TryGetValue(header.Trim(), out var collectionType))
            return new Resolution(collectionType, IsCollection: true);

        var kebab = Kebab(header);
        if (SingularTypes.Contains(kebab))
            return new Resolution(kebab, IsCollection: false);

        return null;
    }

    /// <summary>"Expected Result" → "expected-result"; "Summary" → "summary".</summary>
    private static string Kebab(string header) =>
        string.Join('-', header.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
              .ToLowerInvariant();
}
