using System.Text.RegularExpressions;

namespace ArchTests;

// Responsive-convention guards: the mobile-responsiveness system's placement rules
// (docs/mobile-responsiveness-strategy.md, src/ABox.Morph/Theme/containers.css) made mechanical.
// The strategy's Definition of done calls the convention "grep-checkable" — these are that grep,
// run on every `dotnet test` instead of by whoever remembers. They scan authored CSS on disk
// (StyleSheets), so an uncompiled or solution-excluded stylesheet is governed too.
public partial class ResponsiveTests
{
    // A width-feature viewport @media prelude — the construct components must never use.
    [GeneratedRegex(@"@media[^{]*\((?:max|min)-width\s*:\s*(\d+(?:\.\d+)?)px", RegexOptions.IgnoreCase)]
    private static partial Regex WidthMedia();

    // A containment declaration that imposes SIZE containment (container-type or the container
    // shorthand). container-name and scroll-state-only containment don't match — they carry no
    // inline-size containment and are legal wherever they're needed.
    [GeneratedRegex(@"\bcontainer(?:-type)?\s*:[^;{}]*\binline-size\b", RegexOptions.IgnoreCase)]
    private static partial Regex SizeContainment();

    // The grid's viewport fallback rides out a soak period, then leaves (see the TODO in the file).
    private const string SoakException = "src/ABox.Morph/Components/Grid/grid.css";
    private const string ContainerVocabulary = "src/ABox.Morph/Theme/containers.css";
    private const string ViewportJs = "src/ABox.Client.Ui/wwwroot/js/viewport.js";

    [Rule("Component CSS adapts to its container, not the viewport")]
    public void NoViewportMediaOutsideTheShell()
    {
        var offenders = StyleSheets.AuthoredCss()
            .Where(f => !StyleSheets.IsShell(f) && f != SoakException)
            .Where(f => WidthMedia().IsMatch(StyleSheets.Read(f)))
            .ToList();

        Assert.True(offenders.Count == 0,
            $"""
            Width @media found outside the app shells:
            {Bullets(offenders)}
            A component's narrow form must apply when its SLOT is narrow, not just the screen — use a
            @container rule in the component's own CSS (the panel/host/stage tier in containers.css is
            already queryable). Viewport @media is legal only in app-shell CSS, where the shell's
            container genuinely is the viewport. (grid.css's fallback is a TODO'd soak-period exception.)
            """);
    }

    [Rule("Only the container tier declares size containment")]
    public void OnlyTheContainerVocabularyDeclaresSizeContainment()
    {
        var offenders = StyleSheets.AuthoredCss()
            .Where(f => f != ContainerVocabulary)
            .Where(f => SizeContainment().IsMatch(StyleSheets.Read(f)))
            .ToList();

        Assert.True(offenders.Count == 0,
            $"""
            container-type with size containment declared outside Theme/containers.css:
            {Bullets(offenders)}
            The queryable boxes are a curated roster (containers.css) — atoms are never containers:
            inline-size containment kills shrink-to-fit width (the spec's anti-circularity rule). Add
            the box to the vocabulary if it truly is a container; scroll-state containment (state, not
            size) stays free.
            """);
    }

    [Rule("Viewport band edges are 600 and 960 everywhere")]
    public void BandEdgesAgreeAcrossCssAndJs()
    {
        var allowed = new[] { "600", "960" };
        var offenders = new List<string>();
        var found = 0;

        foreach (var file in StyleSheets.AuthoredCss())
        {
            foreach (Match m in WidthMedia().Matches(StyleSheets.Read(file)))
            {
                found++;
                if (!allowed.Contains(m.Groups[1].Value, StringComparer.Ordinal))
                    offenders.Add($"{file}: {m.Value}");
            }
        }

        if (found == 0)
            throw new InvalidOperationException(
                "No width @media found anywhere — the band-edge guard would be vacuously green; " +
                "if the soak fallback was removed, delete this scan's CSS half rather than let it rot.");

        var viewportJs = StyleSheets.Read(ViewportJs);
        if (!Regex.IsMatch(viewportJs, @"COMPACT_MAX\s*=\s*600\b"))
            offenders.Add($"{ViewportJs}: COMPACT_MAX is not 600");
        if (!Regex.IsMatch(viewportJs, @"MEDIUM_MAX\s*=\s*960\b"))
            offenders.Add($"{ViewportJs}: MEDIUM_MAX is not 960");

        Assert.True(offenders.Count == 0,
            $"""
            Viewport band edges drifted from 600/960:
            {Bullets(offenders)}
            The bands (Compact ≤600 < Medium ≤960 < Wide) are one definition with several consumers —
            viewport.js's matchMedia edges, the shell @media, the grid's soak fallback, ViewportBand's
            docs. A different width literal in a viewport @media means either a drifted edge (fix the
            number) or a brand-new band (a design decision: update viewport.js, ViewportBand, and this
            rule together).
            """);
    }

    private static string Bullets(IEnumerable<string> items) =>
        string.Join(Environment.NewLine, items.Select(i => $"  * {i}"));
}
