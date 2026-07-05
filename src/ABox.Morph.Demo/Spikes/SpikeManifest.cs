namespace ABox.Morph.Demo.Spikes;

/// <summary>
/// A hosted spike: a throwaway prototype that lives inside this demo at <c>/spikes/{Slug}</c> and is
/// lazy-loaded on navigation there.
/// </summary>
/// <param name="Slug">URL segment under <c>/spikes/</c> and the spike's route prefix.</param>
/// <param name="Title">Card title on the <c>/spikes</c> index.</param>
/// <param name="Summary">One-line description on the index card.</param>
/// <param name="Assemblies">
/// The <c>.wasm</c> files to lazy-load before the spike's pages render — the spike's own assembly
/// plus any deps unique to it (not shared with the demo). These are deferred out of the eager boot
/// set via <c>&lt;BlazorWebAssemblyLazyLoad&gt;</c> in the demo csproj, so they only download when a
/// user actually opens the spike. Keep the two lists in sync.
/// </param>
public sealed record Spike(string Slug, string Title, string Summary, string[] Assemblies);

/// <summary>
/// The list of hosted spikes. This is deliberately a plain string manifest, NOT a runtime reflection
/// scan of the spike assemblies: reading a spike's metadata by reflection would force its assembly to
/// load eagerly and defeat the lazy loading. The index page renders from these strings alone, pulling
/// in no spike code until the user navigates into one.
///
/// Adding a spike = one entry here + the matching <c>&lt;BlazorWebAssemblyLazyLoad&gt;</c> line(s) in
/// the demo csproj (the project reference itself is picked up automatically by the
/// <c>spike/hosted/*</c> glob).
/// </summary>
public static class SpikeManifest
{
    public static readonly IReadOnlyList<Spike> All =
    [
        new("doc-render", "Doc Render",
            "Block-based document renderer over the published server catalog (ABox.Api) — parses a doc and dispatches each block to a hand-authored render.",
            ["doc-render.wasm", "Markdig.wasm", "ABox.Api.wasm"]),
        new("action-overflow", "Action Overflow",
            "Priority+ toolbar overflow — JS-measured action row that collapses surplus actions into a native-popover ⋯ menu (prototype for MorphActionRow).",
            ["action-overflow.wasm"]),
    ];

    public static Spike? Find(string slug)
    {
        foreach (var s in All)
            if (s.Slug == slug) return s;
        return null;
    }
}
