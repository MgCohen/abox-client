namespace ABox.Client.Ui.Screens.Spikes;

// THROWAWAY visual-spike data. These are sketch-only view models (NOT server contracts) used
// to render candidate screens against realistic content. Delete the whole Spikes/ folder once a
// visual direction is chosen. See the command-center / client-architecture docs for the real flow.

public enum RunState { Done, Running, Pending, Failed, Queued }
public enum PrState { Draft, Open, ChecksFailed, Merged }

public sealed record Op(string Name, RunState State, string Summary, string Duration, int Progress);
public sealed record Decision(string Kind, string Prompt, string Answer, string Source, bool Human, string At);
public sealed record RunRow(string Project, string Flow, string Title, string Phase, int Progress, string When, RunState State);
public sealed record FlowOption(string Name, string Blurb, string[] Steps);

// ---- records for the round-2 spikes (flows catalog, agents, PRs, decisions inbox) ----
public sealed record FlowCard(string Name, string Blurb, string Icon, string[] Steps, int Runs, string AvgDuration);
public sealed record AgentRow(string Name, string Role, RunState State, string Doing, string Project, int RunsToday);
public sealed record PrRow(int Number, string Title, string Project, string Branch, PrState State, int Plus, int Minus, string Checks, string Agent, string When);
public sealed record InboxItem(string Kind, string Prompt, string Project, string Run, string[] Options, string Age, bool Urgent);

public static class SpikeData
{
    // ---- one live run (the Run console screens) ----
    public const string RunTitle = "Add OAuth login";
    public const string RunProject = "Atlas Orchestrator";
    public const string RunFlow = "feature-dev";
    public const string RunPhase = "Building";
    public const int RunVersion = 7;
    public const string RunStarted = "12m ago";

    public static readonly Op[] Operations =
    [
        new("Plan changes",       RunState.Done,    "5 files · 2 new endpoints",      "0:42", 100),
        new("Scaffold module",    RunState.Done,    "Created Features/Auth slice",     "1:15", 100),
        new("Implement",          RunState.Running, "Writing OAuthHandler.cs",         "3:08", 60),
        new("Run tests",          RunState.Pending, "24 tests queued",                 "—",    0),
        new("Open pull request",  RunState.Pending, "Targets main",                    "—",    0),
    ];

    public static readonly Decision[] Decisions =
    [
        new("Approval", "Approve the implementation plan?", "Approved",                "You",     true,  "11m ago"),
        new("Choice",   "Which OAuth library?",             "AspNet.Security.OAuth",   "Planner", false, "10m ago"),
        new("Approval", "Push branch to remote?",           "Waiting…",                "—",       true,  "now"),
    ];

    public static readonly (string Name, RunState State, string Doing)[] Agents =
    [
        ("Planner",  RunState.Done,    "Plan accepted"),
        ("Builder",  RunState.Running, "Writing OAuthHandler.cs"),
        ("Reviewer", RunState.Pending, "Idle"),
    ];

    // ---- many runs (the Runs feed screens) ----
    public static readonly RunRow[] Runs =
    [
        new("Atlas Orchestrator", "feature-dev", "Add OAuth login",         "Building", 60,  "12m",  RunState.Running),
        new("Nebula Pipeline",    "bugfix",      "Fix flaky upload test",   "Review",   85,  "3m",   RunState.Running),
        new("Helios Data Mesh",   "refactor",    "Split the ingest module", "Planning", 20,  "1m",   RunState.Running),
        new("Quantum Ledger",     "feature-dev", "Export ledger to CSV",    "Done",     100, "1h",   RunState.Done),
        new("Vega Realtime Sync", "release",     "Cut v2.3.0",              "Review",   40,  "22m",  RunState.Failed),
        new("Atlas Orchestrator", "docs",        "Refresh API reference",   "Queued",   0,   "2m",   RunState.Queued),
    ];

    // ---- catalog (the Start-a-run screens) ----
    public static readonly string[] Projects =
        ["Atlas Orchestrator", "Nebula Pipeline", "Quantum Ledger", "Helios Data Mesh", "Vega Realtime Sync"];

    public static readonly FlowOption[] Flows =
    [
        new("feature-dev", "Plan, implement, test and open a PR for a new feature.", ["Plan", "Scaffold", "Implement", "Test", "Open PR"]),
        new("bugfix",      "Reproduce, fix and verify a defect.",                    ["Reproduce", "Fix", "Verify", "Open PR"]),
        new("refactor",    "Restructure code without changing behaviour.",           ["Analyze", "Refactor", "Test"]),
        new("release",     "Cut a release: changelog, tag and publish.",             ["Changelog", "Tag", "Publish"]),
    ];

    // ---- flows catalog ----
    public static readonly FlowCard[] FlowCatalog =
    [
        new("feature-dev", "Plan, implement, test and open a PR for a new feature.", "✦", ["Plan", "Scaffold", "Implement", "Test", "Open PR"], 128, "12m"),
        new("bugfix",      "Reproduce, fix and verify a defect, then open a PR.",     "✓", ["Reproduce", "Fix", "Verify", "Open PR"], 86, "7m"),
        new("refactor",    "Restructure code without changing behaviour.",            "↻", ["Analyze", "Refactor", "Test"], 41, "15m"),
        new("release",     "Cut a release: changelog, tag and publish.",              "▲", ["Changelog", "Tag", "Publish"], 23, "5m"),
        new("docs",        "Draft and update documentation from the codebase.",       "✎", ["Outline", "Draft", "Review"], 34, "9m"),
        new("triage",      "Label, prioritise and route an incoming issue.",          "⚑", ["Read", "Label", "Assign"], 57, "3m"),
    ];

    // ---- agents roster ----
    public static readonly AgentRow[] AgentRoster =
    [
        new("Planner",  "Plans work",     RunState.Done,    "Idle · plan accepted",          "Atlas Orchestrator", 9),
        new("Builder",  "Writes code",    RunState.Running, "Writing OAuthHandler.cs",       "Atlas Orchestrator", 6),
        new("Reviewer", "Reviews diffs",  RunState.Pending, "Idle",                          "—",                  4),
        new("Tester",   "Runs tests",     RunState.Running, "Running 24 tests",              "Nebula Pipeline",    7),
        new("Releaser", "Cuts releases",  RunState.Failed,  "Blocked · failing checks",      "Vega Realtime Sync", 2),
        new("Scribe",   "Writes docs",    RunState.Pending, "Idle",                          "—",                  3),
    ];

    // ---- pull requests ----
    public static readonly PrRow[] PullRequests =
    [
        new(412, "Add OAuth login",          "Atlas Orchestrator", "feature/oauth-login",   PrState.Open,         248, 12,  "3 / 4 passing", "Builder",  "12m"),
        new(411, "Fix flaky upload test",    "Nebula Pipeline",    "bugfix/flaky-upload",   PrState.Open,         36,  18,  "passing",       "Tester",   "3m"),
        new(409, "Export ledger to CSV",     "Quantum Ledger",     "feature/csv-export",    PrState.Merged,       190, 4,   "passing",       "Builder",  "1h"),
        new(408, "Split the ingest module",  "Helios Data Mesh",   "refactor/ingest-split", PrState.Draft,        512, 330, "not run",       "Builder",  "1m"),
        new(405, "Cut v2.3.0",               "Vega Realtime Sync", "release/v2.3.0",        PrState.ChecksFailed, 22,  6,   "1 / 5 failing", "Releaser", "22m"),
        new(404, "Refresh API reference",    "Atlas Orchestrator", "docs/api-reference",    PrState.Open,         88,  40,  "passing",       "Scribe",   "30m"),
    ];

    // ---- decisions / approvals inbox ----
    public static readonly InboxItem[] Inbox =
    [
        new("Approval", "Push branch feature/oauth-login to remote?",      "Atlas Orchestrator", "Add OAuth login",        ["Approve", "Hold"],                          "now", true),
        new("Choice",   "Which migration strategy for the ledger export?", "Quantum Ledger",     "Export ledger to CSV",   ["Streaming", "Batch", "Let agent decide"],   "4m",  true),
        new("Approval", "Merge PR #411 — all checks passing?",             "Nebula Pipeline",    "Fix flaky upload test",  ["Merge", "Request changes"],                "9m",  false),
        new("Input",    "Provide the changelog highlights for v2.3.0.",    "Vega Realtime Sync", "Cut v2.3.0",             ["Write…", "Auto-generate"],                  "18m", false),
        new("Approval", "Refactor touches 14 files — proceed?",            "Helios Data Mesh",   "Split the ingest module",["Proceed", "Scope down", "Cancel"],          "22m", false),
    ];

    // state → presentation helpers (kept here so every spike renders status identically)
    public static string Cls(this RunState s) => s switch
    {
        RunState.Done => "done",
        RunState.Running => "running",
        RunState.Failed => "failed",
        RunState.Queued => "queued",
        _ => "pending",
    };

    public static string Label(this RunState s) => s switch
    {
        RunState.Done => "Done",
        RunState.Running => "Running",
        RunState.Failed => "Failed",
        RunState.Queued => "Queued",
        _ => "Pending",
    };

    // PR state → the same dot palette (reusing RunState's css classes) + a label.
    public static string Cls(this PrState s) => s switch
    {
        PrState.Open => "running",
        PrState.Merged => "done",
        PrState.ChecksFailed => "failed",
        _ => "pending",
    };

    public static string Label(this PrState s) => s switch
    {
        PrState.Open => "Open",
        PrState.Merged => "Merged",
        PrState.ChecksFailed => "Checks failed",
        _ => "Draft",
    };
}
