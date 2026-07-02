using ABox.Morph.Demo.Spikes;

namespace ABox.Morph.Demo.Explorations;

/// <summary>What kind of thing an exploration is — drives the badge on the gallery card.</summary>
public enum ExplorationKind
{
    /// <summary>An independent library we're exploring (permanent, first-class, eager). E.g. Morph.</summary>
    Library,
    /// <summary>A throwaway prototype (lazy-loaded RCL under spike/hosted/). E.g. doc-render.</summary>
    Spike,
}

/// <summary>One card on the root gallery: a title, a blurb, its kind, and where "Open" goes.</summary>
public sealed record Exploration(string Title, string Summary, ExplorationKind Kind, string Route);

/// <summary>
/// The root gallery's model. The app inverted from "Morph demo with a Spikes tab" to a plain
/// <em>gallery of explorations</em>: Morph is one entry (a library to explore, not a spike), the
/// hosted spikes are the rest, and future entries slot in alongside.
///
/// Spikes are NOT re-listed here by hand — they're projected from <see cref="SpikeManifest"/>, which
/// stays the single source of truth for adding a spike (see spike/hosted/README.md). This catalog
/// just layers the non-spike entries (Morph) on top for the gallery.
/// </summary>
public static class ExplorationCatalog
{
    private static readonly Exploration Morph = new(
        "Morph",
        "The neumorphic component library — shapes, styles, materials, and route transitions. Not a spike: an independent library to explore.",
        ExplorationKind.Library,
        "/morph");

    public static IReadOnlyList<Exploration> All { get; } =
    [
        Morph,
        .. SpikeManifest.All.Select(s => new Exploration(s.Title, s.Summary, ExplorationKind.Spike, $"/spikes/{s.Slug}")),
    ];
}
