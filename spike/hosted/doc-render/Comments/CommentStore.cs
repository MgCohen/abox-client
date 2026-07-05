using DocRender.Parsing;

namespace DocRender.Comments;

/// <summary>One comment left on a block. <see cref="Author"/> is a placeholder until the
/// client has identity; the record shape is what would go over the wire to the server.</summary>
public sealed record BlockComment(string Author, string Text, DateTimeOffset At);

/// <summary>
/// The comments of one document, keyed by block anchor. In-memory only — the spike's stand-in for
/// the server-side per-block discussion feature: the render layer talks to this seam, so swapping
/// the backing (POST the comment back as a prompt, subscribe to others') never touches the blocks.
/// The same anchor→payload shape is where agent-attached block metadata (reasoning, open questions
/// that don't belong in the doc body) would hang later.
///
/// It also carries the one piece of UI state the feature needs — WHICH block's thread is open —
/// because the discussion renders as a single page-level modal (CommentDialog), not inside the
/// block: the doc must render identically with or without comments. A block's 💬 calls
/// <see cref="OpenThread"/>; the dialog observes <see cref="Changed"/>.
/// </summary>
public sealed class DocCommentSession
{
    private readonly Dictionary<string, List<BlockComment>> _byAnchor = [];

    /// <summary>Raised on any change — a comment added, the dialog opened/closed. Subscribers
    /// (the dialog, each block's badge) just re-render; state lives here.</summary>
    public event Action? Changed;

    public string? OpenAnchor { get; private set; }
    public string? OpenTitle { get; private set; }
    public string? OpenType { get; private set; }

    public IReadOnlyList<BlockComment> For(string anchor) =>
        _byAnchor.TryGetValue(anchor, out var list) ? list : [];

    public int Count(string anchor) =>
        _byAnchor.TryGetValue(anchor, out var list) ? list.Count : 0;

    public void Add(string anchor, string text, string author = "you")
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!_byAnchor.TryGetValue(anchor, out var list)) _byAnchor[anchor] = list = [];
        list.Add(new BlockComment(author, text.Trim(), DateTimeOffset.Now));
        Changed?.Invoke();
    }

    public void OpenThread(string anchor, string? title, string? type)
    {
        (OpenAnchor, OpenTitle, OpenType) = (anchor, title, type);
        Changed?.Invoke();
    }

    public void CloseThread()
    {
        (OpenAnchor, OpenTitle, OpenType) = (null, null, null);
        Changed?.Invoke();
    }

    /// <summary>The stable address of a block within its document: the doc engine's own block id
    /// (from the hidden <c>&lt;!-- id: N --&gt;</c> meta) when present, else a type+title fallback
    /// for docs authored without ids.</summary>
    public static string AnchorFor(DocBlock block) =>
        block.Id is int id ? $"#{id}" : $"{block.Type}·{block.Title ?? "untitled"}";
}

/// <summary>Session-lifetime store: one <see cref="DocCommentSession"/> per document, so switching
/// between sample docs (or leaving and re-entering the page) keeps what you wrote.</summary>
public static class CommentStore
{
    private static readonly Dictionary<string, DocCommentSession> _byDoc = [];

    public static DocCommentSession For(string docKey) =>
        _byDoc.TryGetValue(docKey, out var s) ? s : _byDoc[docKey] = new DocCommentSession();
}
