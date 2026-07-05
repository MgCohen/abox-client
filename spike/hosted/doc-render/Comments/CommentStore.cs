using DocRender.Parsing;

namespace DocRender.Comments;

/// <summary>One entry in a block's thread. <see cref="Kind"/> tags what the entry is
/// ("comment" | "feedback" — mirrors which menu action produced it); <see cref="Author"/> is a
/// placeholder until the client has identity. The record shape is what would go over the wire.</summary>
public sealed record BlockComment(string Author, string Text, DateTimeOffset At, string Kind = "comment");

/// <summary>A flavor of the thread dialog — same per-block thread, different framing. Declared as
/// data (not an enum + scattered ternaries) so a new flavor is one line next to the menu action
/// that opens it (see <c>BlockActions</c>): <see cref="Kind"/> tags the entries it produces, the
/// rest is dialog chrome (head chip, composer placeholder, submit button).</summary>
public sealed record ThreadKind(string Kind, string Label, string Placeholder, string Submit);

/// <summary>Everything the interaction layer needs to address a block from page level: its
/// anchor plus the title/type for chrome (dialog head, per-type accent). A collection block also
/// carries refs to its members — the ids mostly live on the <c>###</c> items, but only top-level
/// blocks get a shell/panel, so member-addressed data (lane-A notes) rolls up into the group's
/// panel, labeled per item.</summary>
public sealed record BlockRef(string Anchor, string? Title, string? Type,
    IReadOnlyList<BlockRef>? Members = null);

/// <summary>The block context menu's state: which block it's for and where (viewport coords).</summary>
public sealed record MenuState(BlockRef Block, double X, double Y);

/// <summary>
/// The interaction session of one document. Comments are keyed by block anchor and in-memory
/// only — the spike's stand-in for the server-side per-block discussion feature: the render layer
/// talks to this seam, so swapping the backing (POST the comment back as a prompt, subscribe to
/// others') never touches the blocks. The same anchor→payload shape is where agent-attached block
/// metadata (reasoning, open questions that don't belong in the doc body) would hang later.
///
/// It also carries the UI state the feature needs — which block's context MENU is open (and
/// where), and which block's thread DIALOG is open — because both render as page-level overlays
/// (BlockMenu, CommentDialog), never inside the block: the doc must render identically with or
/// without the feature. A block's nudge/right-click calls <see cref="OpenMenu"/>; a menu action
/// calls <see cref="OpenThread"/>; the overlays observe <see cref="Changed"/>.
/// </summary>
public sealed class DocCommentSession
{
    private readonly Dictionary<string, List<BlockComment>> _byAnchor = [];
    private Dictionary<string, List<BlockAnnotation>> _annByAnchor = [];

    /// <summary>Raised on any change — a comment added, the menu/dialog opened or closed.
    /// Subscribers (the overlays, each block's badge) just re-render; state lives here.</summary>
    public event Action? Changed;

    public MenuState? Menu { get; private set; }
    public BlockRef? OpenBlock { get; private set; }
    public ThreadKind? OpenKind { get; private set; }

    /// <summary>The doc's lane-A sidecar (composer annotations), if this generation has one.</summary>
    public DocAnnotations? Annotations { get; private set; }

    /// <summary>Attach the generation's lane-A sidecar — the page calls this when the doc
    /// (envelope stand-in) loads. Lane A is frozen per generation, so this is the lane's ONLY
    /// write: the render layer just reads. The join is the mechanical id → anchor map the client
    /// promised the server it would be (<c>"#" + BlockId</c>).</summary>
    public void AttachAnnotations(DocAnnotations? set)
    {
        Annotations = set;
        _annByAnchor = (set?.Annotations ?? [])
            .GroupBy(a => $"#{a.BlockId}")
            .ToDictionary(g => g.Key, g => g.ToList());
        Changed?.Invoke();
    }

    public IReadOnlyList<BlockAnnotation> AnnotationsFor(string anchor) =>
        _annByAnchor.TryGetValue(anchor, out var list) ? list : [];

    public int AnnotationCount(string anchor) =>
        _annByAnchor.TryGetValue(anchor, out var list) ? list.Count : 0;

    public IReadOnlyList<BlockComment> For(string anchor) =>
        _byAnchor.TryGetValue(anchor, out var list) ? list : [];

    public int Count(string anchor) =>
        _byAnchor.TryGetValue(anchor, out var list) ? list.Count : 0;

    public void Add(string anchor, string text, string kind = "comment", string author = "you")
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!_byAnchor.TryGetValue(anchor, out var list)) _byAnchor[anchor] = list = [];
        list.Add(new BlockComment(author, text.Trim(), DateTimeOffset.Now, kind));
        Changed?.Invoke();
    }

    public void OpenMenu(BlockRef block, double x, double y)
    {
        Menu = new MenuState(block, x, y);
        Changed?.Invoke();
    }

    public void CloseMenu()
    {
        Menu = null;
        Changed?.Invoke();
    }

    public void OpenThread(BlockRef block, ThreadKind kind)
    {
        Menu = null; // an action was picked — the menu hands over to the dialog
        (OpenBlock, OpenKind) = (block, kind);
        Changed?.Invoke();
    }

    public void CloseThread()
    {
        (OpenBlock, OpenKind) = (null, null);
        Changed?.Invoke();
    }

    /// <summary>Drop all overlay state (menu + dialog). The page calls this when it (re)attaches a
    /// session: the overlays are page-transient UI, but the session outlives the page — without
    /// this, a dialog left open when navigating away would reopen on return (the menu at stale
    /// viewport coords, even).</summary>
    public void ResetUi()
    {
        (Menu, OpenBlock, OpenKind) = (null, null, null);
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
