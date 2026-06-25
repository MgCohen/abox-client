namespace DocRender.Parsing;

/// <summary>
/// A document as received at runtime, parsed into a neutral block tree. The renderers
/// (one per block <see cref="DocBlock.Type"/>) consume this — they never see raw markdown.
/// </summary>
public sealed record DocInstance(
    IReadOnlyDictionary<string, string> FrontMatter,
    string DocType,
    IReadOnlyList<DocBlock> Blocks);

/// <summary>
/// One parsed block. For a singular block (summary, context, …) <see cref="Members"/> is empty
/// and <see cref="Body"/> carries its markdown. For a collection block (phase, open-question, …)
/// the group header itself carries no body; its <see cref="Members"/> are the <c>###</c> items,
/// each a <see cref="DocBlock"/> of the same <see cref="Type"/> with its own attrs/body.
/// </summary>
public sealed record DocBlock(
    string Type,
    int? Id,
    string? Title,
    IReadOnlyDictionary<string, string> Attrs,
    string Body,
    IReadOnlyList<DocBlock> Members)
{
    public bool IsCollection => Members.Count > 0;

    public string? Attr(string key) => Attrs.TryGetValue(key, out var v) ? v : null;
}

/// <summary>
/// A <b>group</b> (segment): a labelled run of blocks of any types bundled together — distinct from
/// a collection, whose members are all one type. NOTE: this is a <i>proposed</i> shape — the server
/// owns the group feature and the catalog/sample docs we have don't yet emit it, so nothing in the
/// parser produces a <see cref="DocGroup"/>; the gallery renders one from fabricated data to show
/// the render. Wire format (how groups appear in the markdown instance) is a server hand-off item.
/// </summary>
public sealed record DocGroup(string? Label, IReadOnlyList<DocBlock> Blocks);
