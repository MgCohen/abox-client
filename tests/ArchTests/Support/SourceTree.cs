namespace ArchTests;

// The physical project layout on disk — the placement guards' input, independent of what compiled.
// ArchUnitNET only sees loaded assemblies; this sees every project folder under src/ the moment it
// exists (Web/Morph/new folders included), so project placement can't be dodged by simply not building,
// and stray build output (gitignored, invisible to the reference graph) is still caught on disk.
// (Namespace-matches-folder is enforced separately by IDE0130 at compile time — see /.editorconfig.)
// The locator throws on a missing root or src so a broken scan can't go vacuously green.
internal static class SourceTree
{
    private const string Marker = "ABox.Client.slnx";
    private static readonly string[] Ignored = { "bin", "obj", "artifacts" };
    // Gitignored third-party tree (e.g. the Playwright browser harness installs it under tests/). Skipped
    // wholesale by every scan: it is NOT escaped .NET output, so its internal `bin/` folders must not trip
    // the stray-output guard, and it holds no first-class csproj.
    private const string Vendored = "node_modules";
    private static readonly char[] Separators = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };

    public static readonly string Root = LocateRoot();
    public static readonly string SrcRoot = RequireDir("src");

    public static IReadOnlyList<string> ProjectTopSegments()
    {
        var segments = Projects().Select(TopSegment).Distinct().ToList();
        if (segments.Count == 0)
            throw new InvalidOperationException(
                $"No *.csproj found under '{SrcRoot}'. The source-tree guard would be vacuously green — " +
                "the locator or layout is broken.");
        return segments;
    }

    public static bool HasTopSegment(string segment) =>
        Projects().Any(p => string.Equals(TopSegment(p), segment, StringComparison.Ordinal));

    // Projects whose csproj is not exactly one folder deep under src/ (src/<Name>/<Name>.csproj). The
    // workspace is flat — one folder per project, no apps/ or samples/ buckets — so a deeper (or
    // shallower) path means a project slipped out of that shape. Returns the offending paths relative to
    // src/. Throws if no project is found at all, so the guard can't pass vacuously.
    public static IReadOnlyList<string> NonFlatProjects()
    {
        var projects = Projects().Select(p => Path.GetRelativePath(SrcRoot, p)).ToList();
        if (projects.Count == 0)
            throw new InvalidOperationException(
                $"No *.csproj found under '{SrcRoot}'. The flat-layout guard would be vacuously green — " +
                "the locator or layout is broken.");

        return projects
            .Where(rel => rel.Split(Separators).Length != 2)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
    }

    // The top-most bin/obj/artifacts folders found under src/ or tests/. The only legal artifacts home is
    // the repo-root /artifacts; any here means a project escaped the root props.
    public static IReadOnlyList<string> StrayBuildOutput() =>
        SourceRoots()
            .SelectMany(root => Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories))
            .Select(d => Path.GetRelativePath(Root, d))
            .Where(rel => !HasSegment(rel, Vendored))
            .Where(IsOutputRoot)
            .OrderBy(d => d, StringComparer.Ordinal)
            .ToList();

    private static IEnumerable<string> SourceRoots()
    {
        yield return SrcRoot;
        var tests = Path.Combine(Root, "tests");
        if (Directory.Exists(tests))
            yield return tests;
    }

    // An output ROOT: its own name is bin/obj/artifacts and no ancestor is — so we report `src/Foo/
    // artifacts` once, not every bin/obj nested beneath it.
    private static bool IsOutputRoot(string relativePath)
    {
        var segments = relativePath.Split(Separators);
        return Ignored.Contains(segments[^1], StringComparer.OrdinalIgnoreCase)
            && !segments[..^1].Any(s => Ignored.Contains(s, StringComparer.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> Projects() =>
        Directory.EnumerateFiles(SrcRoot, "*.csproj", SearchOption.AllDirectories).Where(NotIgnored);

    private static bool NotIgnored(string path) =>
        !Path.GetRelativePath(SrcRoot, path).Split(Separators)
            .Any(seg => Ignored.Contains(seg, StringComparer.OrdinalIgnoreCase)
                        || string.Equals(seg, Vendored, StringComparison.OrdinalIgnoreCase));

    private static bool HasSegment(string relativePath, string segment) =>
        relativePath.Split(Separators).Any(s => string.Equals(s, segment, StringComparison.OrdinalIgnoreCase));

    private static string TopSegment(string path) =>
        Path.GetRelativePath(SrcRoot, path).Split(Separators)[0];

    private static string LocateRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, Marker)))
                return dir.FullName;

        throw new InvalidOperationException(
            $"Could not locate the repo root: no '{Marker}' found walking up from '{AppContext.BaseDirectory}'. " +
            "The source-tree structure guard would be vacuously green — fix the marker or the locator.");
    }

    private static string RequireDir(string name) =>
        Directory.Exists(Path.Combine(Root, name))
            ? Path.Combine(Root, name)
            : throw new DirectoryNotFoundException(
                $"Found '{Marker}' at '{Root}' but no '{name}/' beside it — the structure guard can't run.");
}
