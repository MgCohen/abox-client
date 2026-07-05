namespace ABox.Client.Ui.Core.Viewport;

/// <summary>
/// The named viewport bands, cascaded by <see cref="ViewportProvider"/>. The band edges —
/// <c>600px</c> and <c>960px</c> — deliberately mirror the CSS convention (MorphGrid's container
/// steps, the shell's one <c>@media</c>), defined in <c>js/viewport.js</c>, so C# and CSS never
/// disagree about where "compact" starts.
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
