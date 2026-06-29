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

    /// <summary>
    /// The group this top-level block belongs to, from the <c>group:</c> tag in its hidden meta
    /// comment (<c>&lt;!-- id: N, group: Label --&gt;</c>). Null = ungrouped. Members never carry it.
    /// The client buckets same-group blocks into a <see cref="DocGroup"/> (see DocGrouping).
    /// </summary>
    public string? Group { get; init; }

    public string? Attr(string key) => Attrs.TryGetValue(key, out var v) ? v : null;
}

/// <summary>
/// A <b>group</b> (segment): a labelled run of blocks of any types bundled together — distinct from
/// a collection, whose members are all one type. Built by <see cref="DocGrouping"/> from the
/// <see cref="DocBlock.Group"/> tag each block carries (the agreed wire format — a <c>group:</c> in
/// the hidden meta comment; see docs/doc-engine-render-findings.md §3). The gallery also renders a
/// fabricated one to show the component standalone.
/// </summary>
public sealed record DocGroup(string? Label, IReadOnlyList<DocBlock> Blocks);
