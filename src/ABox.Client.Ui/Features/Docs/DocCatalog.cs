using System.Text.Json;

namespace ABox.Client.Ui.Features.Docs;

/// <summary>
/// The doc-engine vocabulary the client renders against — the parsed form of
/// <c>ABox.Api.doc-catalog.json</c> (embedded in the ABox.Api package, see
/// <see cref="DocCatalogProvider"/>). Blocks are keyed by <c>type</c>, doctypes by <c>docType</c>.
/// </summary>
/// <remarks>
/// The catalog is a <em>code-time</em> spec: you read it to author one renderer per entry, then
/// dispatch incoming documents to those renderers by <c>type</c> at runtime. The only runtime use of
/// the catalog itself is the drift guard (<see cref="CheckInstance"/>).
/// <para>
/// Two wire-shape rules the parser honours, both flagged in the server handoff:
/// <list type="bullet">
/// <item>Scalars arrive as <em>strings</em> (<c>"collection": "true"</c>, not <c>true</c>). Boolean
/// fields go through <see cref="Truthy"/>; other strings are kept verbatim so enum members like
/// <c>[yes, no]</c> are never coerced.</item>
/// <item>The catalog is a <em>superset</em> — it carries internal-tooling doctypes (<c>rulebook</c>,
/// <c>test-template</c>) the product never renders. Resolve by the types you actually receive; on an
/// unknown one, fail loud or degrade, never silently drop.</item>
/// </list>
/// </para>
/// </remarks>
public sealed record DocCatalog(
    string CatalogVersion,
    IReadOnlyDictionary<string, CatalogBlock> Blocks,
    IReadOnlyDictionary<string, CatalogDoctype> Doctypes)
{
    /// <summary>The block definition for <paramref name="type"/>, or <see langword="null"/> if the
    /// catalog has no such block (an unknown type — caller decides fail-loud vs degrade).</summary>
    public CatalogBlock? Block(string type) => Blocks.GetValueOrDefault(type);

    /// <summary>The doctype definition for <paramref name="docType"/>, or <see langword="null"/> if
    /// the catalog has no such doctype.</summary>
    public CatalogDoctype? Doctype(string docType) => Doctypes.GetValueOrDefault(docType);

    /// <summary>
    /// The drift guard. Compares a runtime document instance (its <c>catalogVersion</c>, <c>docType</c>
    /// and the block types it contains) against this packaged vocabulary, so the renderer can fail loud
    /// or degrade on a mismatch rather than dropping content. Note the server bumps
    /// <see cref="CatalogVersion"/> only on breaking changes — additive growth keeps the same version —
    /// so the unknown-type lists, not the version alone, are the real safety net.
    /// </summary>
    public CatalogCompatibility CheckInstance(string instanceVersion, string docType, IEnumerable<string> blockTypes)
    {
        var unknownBlocks = blockTypes.Where(t => !Blocks.ContainsKey(t)).Distinct().ToArray();
        return new CatalogCompatibility(
            PackagedVersion: CatalogVersion,
            InstanceVersion: instanceVersion,
            VersionMatches: string.Equals(CatalogVersion, instanceVersion, StringComparison.Ordinal),
            DoctypeKnown: Doctypes.ContainsKey(docType),
            UnknownBlockTypes: unknownBlocks);
    }

    /// <summary>
    /// Parse the catalog JSON. Hand-walked with <see cref="JsonDocument"/> rather than attribute-bound
    /// deserialization because the wire keeps every scalar as a string and attr shapes are irregular —
    /// this lets <see cref="Truthy"/> apply to boolean fields only, leaving enum members untouched.
    /// </summary>
    public static DocCatalog Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var version = Str(root, "catalogVersion") ?? "";
        var blocks = ParseBlocks(root);
        var doctypes = ParseDoctypes(root);
        return new DocCatalog(version, blocks, doctypes);
    }

    private static IReadOnlyDictionary<string, CatalogBlock> ParseBlocks(JsonElement root)
    {
        var blocks = new Dictionary<string, CatalogBlock>(StringComparer.Ordinal);
        if (!root.TryGetProperty("blocks", out var blocksEl) || blocksEl.ValueKind != JsonValueKind.Object)
            return blocks;

        foreach (var entry in blocksEl.EnumerateObject())
        {
            var b = entry.Value;
            var type = Str(b, "type") ?? entry.Name;
            blocks[type] = new CatalogBlock(
                Type: type,
                Description: Str(b, "description") ?? "",
                Collection: Truthy(Str(b, "collection")),
                Group: Str(b, "group"),
                Attrs: ParseAttrs(b),
                Labels: ParseLabels(b),
                BodyType: b.TryGetProperty("body", out var body) ? Str(body, "type") : null,
                Rubric: ParseStringMap(b, "rubric"));
        }
        return blocks;
    }

    private static IReadOnlyDictionary<string, CatalogDoctype> ParseDoctypes(JsonElement root)
    {
        var doctypes = new Dictionary<string, CatalogDoctype>(StringComparer.Ordinal);
        if (!root.TryGetProperty("doctypes", out var doctypesEl) || doctypesEl.ValueKind != JsonValueKind.Object)
            return doctypes;

        foreach (var entry in doctypesEl.EnumerateObject())
        {
            var d = entry.Value;
            var docType = Str(d, "docType") ?? entry.Name;
            doctypes[docType] = new CatalogDoctype(
                DocType: docType,
                Description: Str(d, "description") ?? "",
                Blocks: ParseStringList(d, "blocks"),
                Required: ParseStringList(d, "required"),
                Attrs: ParseAttrs(d),
                Rubric: ParseStringMap(d, "rubric"));
        }
        return doctypes;
    }

    private static IReadOnlyDictionary<string, CatalogAttr> ParseAttrs(JsonElement owner)
    {
        var attrs = new Dictionary<string, CatalogAttr>(StringComparer.Ordinal);
        if (!owner.TryGetProperty("attrs", out var attrsEl) || attrsEl.ValueKind != JsonValueKind.Object)
            return attrs;

        foreach (var entry in attrsEl.EnumerateObject())
        {
            var a = entry.Value;
            attrs[entry.Name] = new CatalogAttr(
                Type: Str(a, "type"),
                // Enum members are kept verbatim — never run through Truthy, or [yes, no] would corrupt.
                Enum: ParseStringList(a, "enum"),
                Default: Str(a, "default"),
                Required: Truthy(Str(a, "required")));
        }
        return attrs;
    }

    private static IReadOnlyDictionary<string, CatalogLabel> ParseLabels(JsonElement owner)
    {
        var labels = new Dictionary<string, CatalogLabel>(StringComparer.Ordinal);
        if (!owner.TryGetProperty("labels", out var labelsEl) || labelsEl.ValueKind != JsonValueKind.Object)
            return labels;

        foreach (var entry in labelsEl.EnumerateObject())
            labels[entry.Name] = new CatalogLabel(Required: Truthy(Str(entry.Value, "required")));
        return labels;
    }

    private static IReadOnlyDictionary<string, string> ParseStringMap(JsonElement owner, string name)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!owner.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Object)
            return map;

        foreach (var entry in el.EnumerateObject())
            if (entry.Value.ValueKind == JsonValueKind.String)
                map[entry.Name] = entry.Value.GetString()!;
        return map;
    }

    private static IReadOnlyList<string> ParseStringList(JsonElement owner, string name)
    {
        if (!owner.TryGetProperty(name, out var el) || el.ValueKind != JsonValueKind.Array)
            return [];
        return [.. el.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)];
    }

    private static string? Str(JsonElement owner, string name) =>
        owner.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;

    /// <summary>
    /// The doc-engine's truthiness for the string-valued boolean fields (<c>collection</c>,
    /// <c>required</c>): <c>true</c>/<c>yes</c>/<c>on</c>/<c>1</c> are true (case-insensitive),
    /// everything else (including <see langword="null"/>) is false. Deliberately applied only to known
    /// boolean fields — never to enum members.
    /// </summary>
    internal static bool Truthy(string? value) =>
        value is not null &&
        (value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("on", StringComparison.OrdinalIgnoreCase) ||
         value == "1");
}

/// <summary>A block definition from the catalog. <see cref="Collection"/> blocks carry a
/// <see cref="Group"/> heading and repeat as members; singular blocks render once.</summary>
public sealed record CatalogBlock(
    string Type,
    string Description,
    bool Collection,
    string? Group,
    IReadOnlyDictionary<string, CatalogAttr> Attrs,
    IReadOnlyDictionary<string, CatalogLabel> Labels,
    string? BodyType,
    IReadOnlyDictionary<string, string> Rubric);

/// <summary>A doctype definition — an ordered composition of <see cref="Blocks"/>, a
/// <see cref="Required"/> subset of them, and doc-level <see cref="Attrs"/> (e.g. status).</summary>
public sealed record CatalogDoctype(
    string DocType,
    string Description,
    IReadOnlyList<string> Blocks,
    IReadOnlyList<string> Required,
    IReadOnlyDictionary<string, CatalogAttr> Attrs,
    IReadOnlyDictionary<string, string> Rubric);

/// <summary>An attribute definition. A fixed-set attr carries an <see cref="Enum"/> (and optional
/// <see cref="Default"/>); a free attr carries a <see cref="Type"/>. <see cref="Enum"/> members are
/// verbatim catalog strings.</summary>
public sealed record CatalogAttr(
    string? Type,
    IReadOnlyList<string> Enum,
    string? Default,
    bool Required);

/// <summary>A labelled sub-field of a block (the catalog's <c>labels</c>/<c>labelmap</c>), e.g. a
/// rule's <c>Why</c>.</summary>
public sealed record CatalogLabel(bool Required);
