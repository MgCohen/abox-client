namespace ArchTests;

// The authored stylesheets on disk — the responsive-convention guards' input, the CSS analogue of
// SourceTree. The responsive system's rules (docs/mobile-responsiveness-strategy.md) constrain
// WHERE certain CSS constructs may live; only a file scan can see that, so these guards read the
// tree the same way SourceTree does. Generated bundles (*.bundle.css — the MSBuild concat of the
// authored sources) are skipped: they'd double-report every finding. Throws when no stylesheet is
// found so a broken scan can't go vacuously green.
internal static partial class StyleSheets
{
    private static readonly string[] Ignored = { "bin", "obj", "artifacts", "node_modules" };
    private static readonly char[] Separators = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };

    // Repo-root-relative paths (forward slashes) of every authored .css under src/.
    public static IReadOnlyList<string> AuthoredCss()
    {
        var files = Directory.EnumerateFiles(SourceTree.SrcRoot, "*.css", SearchOption.AllDirectories)
            .Where(NotIgnored)
            .Where(f => !f.EndsWith(".bundle.css", StringComparison.OrdinalIgnoreCase))
            .Select(Relative)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        if (files.Count == 0)
            throw new InvalidOperationException(
                $"No authored *.css found under '{SourceTree.SrcRoot}'. The stylesheet guards would be " +
                "vacuously green — the locator or layout is broken.");
        return files;
    }

    // Comment-stripped content: the conventions live in comments too ("never viewport @media"),
    // so scanning raw text would flag the very prose that documents the rule.
    public static string Read(string relativePath)
    {
        var css = File.ReadAllText(Path.Combine(SourceTree.Root, relativePath));
        return CommentRegex().Replace(css, " ");
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"/\*.*?\*/", System.Text.RegularExpressions.RegexOptions.Singleline)]
    private static partial System.Text.RegularExpressions.Regex CommentRegex();

    // App-shell stylesheets — the sanctioned home of viewport @media (strategy §Layer 2: the shell
    // is the only box whose container genuinely IS the viewport).
    public static bool IsShell(string relativePath) =>
        relativePath.EndsWith("/wwwroot/css/app.css", StringComparison.Ordinal)
        || relativePath.EndsWith("/wwwroot/css/welcome.css", StringComparison.Ordinal);

    private static bool NotIgnored(string path) =>
        !Path.GetRelativePath(SourceTree.SrcRoot, path).Split(Separators)
            .Any(seg => Ignored.Contains(seg, StringComparer.OrdinalIgnoreCase));

    private static string Relative(string path) =>
        Path.GetRelativePath(SourceTree.Root, path).Replace(Path.DirectorySeparatorChar, '/');
}
