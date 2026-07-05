namespace ABox.Client.Ui.Core.Viewport;

/// <summary>
/// The named viewport bands, cascaded by <see cref="ViewportProvider"/>. The band edges —
/// <c>600px</c> and <c>960px</c> — mirror the shell's <c>@media</c> convention, defined in
/// <c>js/viewport.js</c>, so C# and CSS never disagree about where "compact" starts. (MorphGrid
/// is NOT on these edges: its container-query steps are content-driven — 900/640/420, the widths
/// where N ~200px cells stop fitting — and measure the grid's own box, not the viewport.)
/// </summary>
public enum ViewportBand
{
    /// <summary>≤ 600px — phones, split panes.</summary>
    Compact,

    /// <summary>601–960px — tablets, narrow windows.</summary>
    Medium,

    /// <summary>&gt; 960px — the desktop default.</summary>
    Wide,
}
