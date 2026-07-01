namespace DocRender.Catalog;

/// <summary>
/// Maps a markdown <c>##</c> header back to a block <c>type</c> — the bit the parser needs. The tables
/// are no longer hand-transcribed: <see cref="LoadFrom"/> <em>derives</em> them from the parsed
/// <see cref="DocCatalog"/> (loaded from the ABox.Api package), so the catalog is the single source of
/// truth and can grow server-side without editing this file.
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
    // Collection group (the "##" header) → block type. Derived from catalog blocks[*].group.
    private static Dictionary<string, string> _groupToType = new(StringComparer.OrdinalIgnoreCase);

    // Every singular (non-collection) block type in the catalog.
    private static HashSet<string> _singularTypes = new(StringComparer.OrdinalIgnoreCase);

    // A block type → the sub-member type it composes (catalog blocks[*].composes), e.g.
    // procedure → step. Drives the parser's third nesting level.
    private static Dictionary<string, string> _composedChild = new(StringComparer.OrdinalIgnoreCase);

    private static bool _loaded;

    /// <summary>
    /// Populate the resolver from the parsed catalog. Call once at startup (WASM <c>Program.cs</c> and
    /// the <c>verify/</c> harness) before any parse. A collection block contributes its
    /// <c>group → type</c> mapping; a singular block contributes its type to the kebab-matched set.
    /// </summary>
    public static void LoadFrom(DocCatalog catalog)
    {
        var groupToType = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var singularTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var composedChild = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var block in catalog.Blocks.Values)
        {
            if (block.Collection)
            {
                // A collection header is its group label; skip a collection with no group (can't be
                // matched from a header) rather than guess.
                if (!string.IsNullOrWhiteSpace(block.Group))
                    groupToType[block.Group] = block.Type;
            }
            else
            {
                singularTypes.Add(block.Type);
            }

            // A member type that composes a child (procedure → step) drives the parser's 3rd level.
            if (block.Composes.Count > 0)
                composedChild[block.Type] = block.Composes[0];
        }

        _groupToType = groupToType;
        _singularTypes = singularTypes;
        _composedChild = composedChild;
        _loaded = true;
    }

    /// <summary>The sub-member type this type composes (e.g. <c>procedure</c> → <c>step</c>), or null
    /// if it composes nothing. Members of a collection whose member type composes a child are parsed
    /// with a third nesting level.</summary>
    public static string? ComposedChild(string type) => _composedChild.GetValueOrDefault(type);

    public readonly record struct Resolution(string Type, bool IsCollection);

    /// <summary>
    /// Resolve a <c>##</c> header to its block type. Returns null when the header matches no known
    /// block — the caller renders that as an unknown-block fallback (forward-compat: a document may
    /// use a block our build predates).
    /// </summary>
    public static Resolution? Resolve(string header)
    {
        if (!_loaded)
            throw new InvalidOperationException(
                "BlockCatalog.Resolve called before LoadFrom — call BlockCatalog.LoadFrom(catalog) at startup.");

        if (_groupToType.TryGetValue(header.Trim(), out var collectionType))
            return new Resolution(collectionType, IsCollection: true);

        var kebab = Kebab(header);
        if (_singularTypes.Contains(kebab))
            return new Resolution(kebab, IsCollection: false);

        return null;
    }

    /// <summary>"Expected Result" → "expected-result"; "Summary" → "summary".</summary>
    private static string Kebab(string header) =>
        string.Join('-', header.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
              .ToLowerInvariant();
}
