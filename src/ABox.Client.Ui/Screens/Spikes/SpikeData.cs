namespace ABox.Client.Ui.Screens.Spikes;

// THROWAWAY visual-spike data. These are sketch-only view models (NOT server contracts) used
// to render candidate screens against realistic content. Delete the whole Spikes/ folder once a
// visual direction is chosen. See the command-center / client-architecture docs for the real flow.

public enum RunState { Done, Running, Pending, Failed, Queued }

public sealed record Op(string Name, RunState State, string Summary, string Duration, int Progress);
public sealed record Decision(string Kind, string Prompt, string Answer, string Source, bool Human, string At);
public sealed record RunRow(string Project, string Flow, string Title, string Phase, int Progress, string When, RunState State);
public sealed record FlowOption(string Name, string Blurb, string[] Steps);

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
}
