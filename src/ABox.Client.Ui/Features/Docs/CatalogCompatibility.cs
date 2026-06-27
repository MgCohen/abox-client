namespace ABox.Client.Ui.Features.Docs;

/// <summary>
/// The result of checking a runtime document instance against the packaged catalog
/// (<see cref="DocCatalog.CheckInstance"/>). The renderer reads this to decide between rendering
/// normally, degrading (render raw + flag), or failing loud — but never silently dropping content.
/// </summary>
/// <param name="PackagedVersion">The <c>catalogVersion</c> the client compiled against.</param>
/// <param name="InstanceVersion">The <c>catalogVersion</c> the live document declared.</param>
/// <param name="VersionMatches">Whether the two versions are equal.</param>
/// <param name="DoctypeKnown">Whether the instance's <c>docType</c> exists in the catalog.</param>
/// <param name="UnknownBlockTypes">Block types in the instance with no catalog entry (distinct).</param>
public sealed record CatalogCompatibility(
    string PackagedVersion,
    string InstanceVersion,
    bool VersionMatches,
    bool DoctypeKnown,
    IReadOnlyList<string> UnknownBlockTypes)
{
    /// <summary>True when the instance matches the packaged vocabulary exactly — same version, a known
    /// doctype, and every block type resolvable. False means the caller must degrade or fail loud.</summary>
    public bool IsCompatible => VersionMatches && DoctypeKnown && UnknownBlockTypes.Count == 0;
}
