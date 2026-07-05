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
    private static readonly string[] InlineHosts = { "*.razor", "*.html" };
    private static readonly char[] Separators = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };

    // Repo-root-relative paths (forward slashes) of every authored style source under src/: the
    // .css files, plus any .razor/.html carrying an inline <style> block. Inline blocks are CSS
    // that never touches a .css file (SpikeStyles.razor is a live example), so a scan that reads
    // only .css files would be blind exactly where the conventions are easiest to break.
    public static IReadOnlyList<string> AuthoredStyleSources()
    {
        var css = Directory.EnumerateFiles(SourceTree.SrcRoot, "*.css", SearchOption.AllDirectories)
            .Where(NotIgnored)
            .Where(f => !f.EndsWith(".bundle.css", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (css.Count == 0)
            throw new InvalidOperationException(
                $"No authored *.css found under '{SourceTree.SrcRoot}'. The stylesheet guards would be " +
                "vacuously green — the locator or layout is broken.");

        var inline = InlineHosts
            .SelectMany(pattern => Directory.EnumerateFiles(SourceTree.SrcRoot, pattern, SearchOption.AllDirectories))
            .Where(NotIgnored)
            .Where(f => File.ReadAllText(f).Contains("<style", StringComparison.OrdinalIgnoreCase));

        return css.Concat(inline)
            .Select(Relative)
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
    }

    // Comment-stripped content. For .razor/.html sources only the <style> block bodies are read:
    // the markup around them isn't CSS, and Razor prose would false-positive the regex guards.
    // Other extensions (.css, and the .js the band-edge guard reads) pass through whole.
    public static string Read(string relativePath)
    {
        var text = File.ReadAllText(Path.Combine(SourceTree.Root, relativePath));
        if (relativePath.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)
            || relativePath.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            text = string.Join('\n', StyleBlockRegex().Matches(text).Select(m => m.Groups[1].Value));
        }
        return CommentRegex().Replace(text, " ");
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"<style[^>]*>(.*?)</style>",
        System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex StyleBlockRegex();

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
