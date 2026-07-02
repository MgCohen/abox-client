using DocRender.Parsing;

namespace DocRender.Demo;

/// <summary>
/// Fabricated sample data for the demo, decoupled from the render gallery itself. Keeping the
/// fixtures here (rather than inline in <c>Gallery.razor</c>) means the gallery page is pure
/// presentation — iterate the data, dispatch through the live registry — and new sample blocks
/// can be added in one obvious place without touching the page. Mirrors the shape the server
/// will emit (a <see cref="DocBlock"/> tree), so the renders are exercised exactly as in prod.
/// </summary>
public static class Fixtures
{
    private static readonly IReadOnlyDictionary<string, string> NoAttrs = new Dictionary<string, string>();

    /// <summary>A singular (prose/leaf) block: a body, no members.</summary>
    public static DocBlock Prose(string type, string title, string body) =>
        new(type, null, title, NoAttrs, body, []);

    /// <summary>A leaf block carrying attributes but no members (image, diagram, embed).</summary>
    public static DocBlock Leaf(string type, string title, string body, params (string key, string val)[] attrs) =>
        new(type, null, title, attrs.ToDictionary(a => a.key, a => a.val), body, []);

    /// <summary>One member of a collection — a titled body with optional attrs.</summary>
    public static DocBlock Member(string title, string body, params (string key, string val)[] attrs) =>
        new("", null, title, attrs.ToDictionary(a => a.key, a => a.val), body, []);

    /// <summary>A collection block: a titled group whose <see cref="DocBlock.Members"/> are its items.</summary>
    public static DocBlock Collection(string type, string title, params DocBlock[] members) =>
        new(type, null, title, NoAttrs, "", members);

    /// <summary>One procedure — a how-to member carrying Context/Outcome labels and composed step
    /// sub-members (the guide family, ABox.Api 0.0.3).</summary>
    public static DocBlock Procedure(string title, string context, string outcome, params DocBlock[] steps) =>
        new("procedure", null, title,
            new Dictionary<string, string> { ["context"] = context, ["outcome"] = outcome }, "", steps);

    /// <summary>One ordered step within a procedure: an enforced ordinal id, an imperative, an optional
    /// Condition label, and optional detail body.</summary>
    public static DocBlock Step(string id, string title, string body, string? condition = null)
    {
        var attrs = new Dictionary<string, string> { ["id"] = id };
        if (condition is not null) attrs["condition"] = condition;
        return new DocBlock("step", null, title, attrs, body, []);
    }

    // ----- Singular prose blocks (one per registered prose render) ----------------------------

    public static readonly DocBlock[] Singular =
    [
        Prose("summary", "Summary",
            "One-paragraph **what-and-why** at the very top — outcome-first, standalone, real prose. " +
            "It binds to `SummaryBlock`, its own 1:1 render."),
        Prose("context", "Context",
            "What exists today and where the gap is. Cite the real files/types: `Domain/Git/Git.cs` runs " +
            "local working-copy ops, while `Features/Git/` is the stubbed PR slice."),
        Prose("expected-result", "Expected Result",
            "The hypothesis — what we expected to find before looking. One short block, not a place for analysis."),
        Prose("analysis", "Analysis",
            "The main investigation. Supports lists:\n\n- evidence walked to the outcome\n- leaning on real sources\n- concrete specifics, not vague claims"),
        Prose("outcome", "Outcome",
            "What was actually found — the conclusion. Answers the questions and says whether the result matched the expectation."),
        Prose("verification", "Verification",
            "How *done* is proven: warning-free build, green tests, and at least one behaviour run end-to-end."),
    ];

    // ----- Collection blocks ------------------------------------------------------------------

    public static readonly DocBlock Scope = Collection("scope", "Scope",
        Member("In scope", "- Branch + PR CRUD\n- Base retarget\n- Two-level merge"),
        Member("Out of scope", "- Approve-as-owner identity → S5\n- Orchestrator graph → B1/B2"));

    public static readonly DocBlock Decisions = Collection("decision", "Decisions",
        Member("Merge-commit for Level-1", "Use a merge commit for L1 stacked merges — a clean merge keeps the parent an ancestor, so descendants only retarget."),
        Member("Never key state on a SHA", "Stable identity is the PR number or branch name — never a commit SHA, which moves under rebases."));

    public static readonly DocBlock Questions = Collection("question", "Questions",
        Member("Should we borrow the provider abstraction?", "Both projects abstract over multiple model backends. Does their shape beat our CLI-substrate seam?"),
        Member("Anything in their agent loop to copy?", "They own a tool-dispatch loop; we delegate the turn. Do the loop mechanics carry over?"));

    public static readonly DocBlock Phases = Collection("phase", "Phases",
        Member("Spikes: retire the unknowns", "Prove the choreography before building the real adapter.", ("status", "done")),
        Member("Real GitHub adapter", "Replace the stub with a real reader behind the seam.", ("status", "doing")),
        Member("Stack system (IStackHost)", "Build the stack primitives the Box consumes.", ("status", "todo")),
        Member("Owner-blocked port", "Awaiting CODEOWNERS review on protected files.", ("status", "blocked"), ("caveat", "pending owner review")));

    public static readonly DocBlock OpenQuestions = Collection("open-question", "Open Questions",
        Member("GitHub client library", "Octokit.NET (typed, official) vs raw HttpClient vs shelling `gh`.", ("lean", "Octokit.NET")),
        Member("Level-2 merge method", "Squash vs merge-commit for the box → main final merge.", ("lean", "defer to S2.3/B2")));

    public static readonly DocBlock Quotations = Collection("quotation", "Quotations",
        Member("Completion is model-declared, not timed", "\"The agent declares when the job is done… Never trail off mid-task.\"", ("source", "src/agent_loop.py")),
        Member("Tools execute immediately upon detection", "\"There is no approval step — the loop is autonomous-only.\"", ("source", "Odysseus README")));

    // Guide/rubric families (ABox.Api 0.0.3). procedure nests steps; criterion is a plain collection.
    public static readonly DocBlock Procedures = Collection("procedure", "Procedures",
        Procedure("Adding a block render",
            "A catalog type has no render yet, so it degrades to the fallback.",
            "The block renders through the live registry; see it on /gallery.",
            Step("1", "Create the component", "Add `Blocks/FooBlock.razor` with `@inherits BlockBase`."),
            Step("2", "Register the type", "Add `[\"foo\"] = typeof(FooBlock)` to `BlockRegistry`."),
            Step("3", "Give it a visual identity", "Add a `[data-type=\"foo\"]` palette + icon line.", condition: "only if you want a distinct accent")),
        Procedure("Arming a live preview",
            "Your branch has an open PR and you want a shareable running build.",
            "A preview URL is posted on the PR and refreshes on every push.",
            Step("1", "Add the preview label", "Set `preview:demo` on the PR — the demo host and every spike in it preview together."),
            Step("2", "Push a commit", "CI deploys and comments the URL.")));

    public static readonly DocBlock Criteria = Collection("criterion", "Criteria",
        Member("Reads standalone", "Makes sense with no external context — no references to a source dump or prior chat."),
        Member("Right block for the content", "Each piece sits in the block type that fits it; nothing forced into the wrong shape."),
        Member("No filler", "Every block carries real substance; no empty or ceremonial sections."));

    public static readonly DocBlock[] Collections =
        [Scope, Decisions, Questions, Phases, OpenQuestions, Quotations, Procedures, Criteria];

    /// <summary>One member of each collection type, to show the item render standalone (no group wrapper).</summary>
    public static readonly (string type, DocBlock member)[] StandaloneItems =
    [
        ("scope", Scope.Members[0]),
        ("decision", Decisions.Members[0]),
        ("question", Questions.Members[0]),
        ("phase", Phases.Members[0]),
        ("open-question", OpenQuestions.Members[0]),
        ("quotation", Quotations.Members[0]),
    ];

    // ----- Experimental / preview blocks (NOT yet in the server catalog) -----------------------
    // These exercise renders we may or may not have demand for — see docs/doc-engine-render-findings.md.

    public static readonly DocBlock Diagram = Leaf("diagram", "Stacked-merge choreography",
        """
        flowchart TD
            A[Feature branch] -->|open PR| B(PR #123)
            B --> C{CI green?}
            C -->|yes| D[Level-1 merge commit]
            C -->|no| B
            D --> E[Retarget descendants]
            E --> F[[Box → main]]
        """,
        ("engine", "mermaid"));

    public static readonly DocBlock Sequence = Leaf("diagram", "Turn delegation",
        // Actor ids are single letters with `as` display labels — mermaid's sequence grammar rejects
        // some bare words (e.g. "Box") as actor names, so alias them.
        """
        sequenceDiagram
            participant B as Box
            participant A as Agent
            participant T as Tool
            B->>A: delegate turn
            A->>T: dispatch
            T-->>A: result
            A-->>B: declare done
        """,
        ("engine", "mermaid"));

    public static readonly DocBlock Image = Leaf("image", "Architecture overview",
        "The three heads share one UI; the server is the single source of live data.",
        ("src", "https://placehold.co/720x360/6c5ce7/ffffff?text=ABox+architecture"),
        ("alt", "ABox architecture: one UI, three heads, one server"),
        ("caption", "One UI, three heads — web, PC, mobile — over the shared ABox.Server."));

    public static readonly DocBlock Links = new("link", null, "References",
        NoAttrs, "",
        [
            Member("Octokit.NET", "Official typed GitHub API client for .NET.", ("url", "https://github.com/octokit/octokit.net")),
            Member("Mermaid", "Diagrams and charts from text, rendered in the browser.", ("url", "https://mermaid.js.org/")),
            Member("oEmbed spec", "The format providers use to expose embeddable representations.", ("url", "https://oembed.com/")),
        ]);

    public static readonly DocBlock Checklist = new("checklist", null, "Release checklist",
        NoAttrs, "",
        [
            Member("Warning-free build", "", ("checked", "true")),
            Member("Green tests", "", ("checked", "true")),
            Member("Behaviour run end-to-end", "", ("checked", "false")),
            Member("Docs updated", "", ("checked", "false")),
        ]);

    public static readonly DocBlock Embed = Leaf("embed", "Design board (Miro)",
        "Live, read-only embed of the shared design board.",
        ("provider", "miro"),
        ("src", "https://miro.com/app/live-embed/uXjVPlaceholder/"),
        ("title", "ABox design board"));

    /// <summary>Experimental leaf/preview blocks for the gallery's preview section.</summary>
    public static readonly DocBlock[] Previews =
        [Diagram, Sequence, Image, Links, Checklist, Embed];

    // ----- Groups (segments) ------------------------------------------------------------------

    /// <summary>A group bundling blocks of different types into one labelled segment.</summary>
    public static readonly DocGroup GroupDemo = new(
        "Milestone 1 — Foundations",
        [
            Prose("summary", "Summary",
                "A segment can gather **mixed block types** under one heading — here a prose summary, " +
                "a scope collection, and a phase collection travel together as one unit."),
            Scope,
            Phases,
        ]);

    /// <summary>Several groups, for rendering a document as a set of tabs (one tab per group).</summary>
    public static readonly IReadOnlyList<DocGroup> TabGroups =
    [
        new("Overview", [Singular[0], Scope]),
        new("Plan", [Phases, Decisions]),
        new("Open", [OpenQuestions, Questions]),
        new("Diagrams", [Diagram, Sequence]),
    ];

    /// <summary>A block type with no registered render → exercises the UnknownBlock fallback.</summary>
    public static readonly DocBlock Unknown =
        new("gantt-chart", null, "Gantt chart", NoAttrs,
            "A future block type our build predates. The view degrades to the raw body instead of crashing.", []);
}
