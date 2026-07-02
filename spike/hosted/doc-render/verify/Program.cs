using DocRender.Catalog;
using DocRender.Parsing;

// Derive the parser's block resolver from the real catalog (the ABox.Api package), same as the app.
BlockCatalog.LoadFrom(DocCatalogProvider.Load());

// Output is redirected to the repo's /artifacts sink, so walk up to find the bundled docs.
var docsDir = FindDocsDir(AppContext.BaseDirectory)
    ?? throw new DirectoryNotFoundException("Could not locate spike/hosted/doc-render/wwwroot/sample-docs");

static string? FindDocsDir(string start)
{
    var rel = Path.Combine("spike", "hosted", "doc-render", "wwwroot", "sample-docs");
    for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
    {
        var candidate = Path.Combine(dir.FullName, rel);
        if (Directory.Exists(candidate)) return candidate;
    }
    return null;
}

// Mirror of BlockRegistry's keys (the Razor project can't be referenced from a console).
var registered = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "summary", "context", "expected-result", "analysis", "outcome", "verification",
    "scope", "decision", "question", "phase", "open-question", "quotation",
    "procedure", "criterion",
};
bool Registered(string type) => registered.Contains(type);

string[] files =
[
    "git-feature.plan.md",
    "claude-stop-hook.plan.md",
    "odysseus.research.md",
    "doc-render.guide.md",
    "docs.rubric.md",
];

var failures = 0;

foreach (var file in files)
{
    var path = Path.Combine(docsDir, file);
    var doc = DocParser.Parse(File.ReadAllText(path));

    Console.WriteLine($"=== {file}  ->  docType={doc.DocType}  blocks={doc.Blocks.Count}");
    foreach (var kv in doc.FrontMatter)
        Console.WriteLine($"    front: {kv.Key} = {kv.Value}");

    foreach (var b in doc.Blocks)
    {
        var mark = Registered(b.Type) ? "ok" : "UNKNOWN";
        var idText = b.Id is { } id ? $"#{id}" : "-";
        Console.WriteLine($"  [{mark,7}] {b.Type,-16} {idText,-4} \"{b.Title}\"  members={b.Members.Count}");

        if (!Registered(b.Type)) failures++;

        foreach (var m in b.Members)
        {
            var attrs = m.Attrs.Count == 0 ? "" : "  {" + string.Join(", ", m.Attrs.Select(a => $"{a.Key}={a.Value}")) + "}";
            var mIdText = m.Id is { } mid ? $"#{mid}" : "-";
            var subText = m.Members.Count > 0 ? $"  steps={m.Members.Count}" : "";
            Console.WriteLine($"             - {mIdText,-4} \"{Trunc(m.Title, 44)}\"{attrs}{subText}");
            // A composed member (a procedure) carries sub-members instead of a body — not empty.
            if (m.Members.Count == 0 && m.Body.Length == 0) { Console.WriteLine("               !! EMPTY BODY"); failures++; }
        }

        if (b.Members.Count == 0 && b.Body.Length == 0) { Console.WriteLine("               !! EMPTY BODY"); failures++; }
    }
    Console.WriteLine();
}

// A minimal contract check that mirrors the live samples (keeps the harness honest).
Check("git-feature has 7 top blocks", () => Count("git-feature.plan.md") == 7);
Check("git-feature phases = 4 with status attrs", () =>
    Members("git-feature.plan.md", "phase").All(m => m.Attrs.ContainsKey("status")) &&
    Members("git-feature.plan.md", "phase").Count == 4);
Check("git-feature open-questions carry lean", () =>
    Members("git-feature.plan.md", "open-question").All(m => m.Attrs.ContainsKey("lean")));
Check("odysseus quotations carry source", () =>
    Members("odysseus.research.md", "quotation").All(m => m.Attrs.ContainsKey("source")));
Check("odysseus is research with question+outcome", () =>
{
    var d = ParseFile("odysseus.research.md");
    return d.DocType == "research"
        && d.Blocks.Any(b => b.Type == "question")
        && d.Blocks.Any(b => b.Type == "outcome");
});
Check("guide is a guide with procedures", () =>
{
    var d = ParseFile("doc-render.guide.md");
    return d.DocType == "guide" && d.Blocks.Any(b => b.Type == "procedure");
});
Check("guide procedures nest steps with heading ordinals", () =>
{
    var procs = Members("doc-render.guide.md", "procedure");
    return procs.Count >= 2
        && procs.All(p => p.Members.Count > 0)                                   // every procedure has steps
        && procs.All(p => p.Members.All(s => s.Type == "step"))                  // sub-members are steps
        && procs.All(p => p.Members.All(s => s.Attr("id") is { Length: > 0 }));  // ordinal lifted from "N. …"
});
Check("guide procedures carry context + outcome labels", () =>
    Members("doc-render.guide.md", "procedure")
        .All(p => p.Attr("context") is not null && p.Attr("outcome") is not null));
Check("rubric is a rubric with criteria + testType", () =>
{
    var d = ParseFile("docs.rubric.md");
    return d.DocType == "rubric"
        && d.FrontMatter.ContainsKey("testType")
        && Members("docs.rubric.md", "criterion").Count >= 3;
});

Console.WriteLine(failures == 0 ? "\nPARSER OK — every block resolves to a render, no empty bodies."
                                : $"\nPARSER FAILURES: {failures}");
return failures;

DocInstance ParseFile(string f) => DocParser.Parse(File.ReadAllText(Path.Combine(docsDir, f)));
int Count(string f) => ParseFile(f).Blocks.Count;
List<DocBlock> Members(string f, string type) =>
    ParseFile(f).Blocks.Where(b => b.Type == type).SelectMany(b => b.Members).ToList();

void Check(string name, Func<bool> assert)
{
    bool ok;
    try { ok = assert(); } catch { ok = false; }
    Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {name}");
    if (!ok) failures++;
}

static string Trunc(string? s, int n) => s is null ? "" : s.Length <= n ? s : s[..n] + "…";
