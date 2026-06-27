using System.Reflection;

namespace ABox.Client.Ui.Features.Docs;

/// <summary>
/// Loads the doc-engine catalog once from the embedded <c>ABox.Api.doc-catalog.json</c> resource and
/// exposes the parsed <see cref="Catalog"/>. Registered as a singleton (the catalog is immutable and
/// compiled-in) by <c>AddDocs()</c>.
/// </summary>
/// <remarks>
/// <c>ABox.Api.dll</c> is a <em>marker</em> assembly — it carries the resource but no types — so it is
/// reached by name via <see cref="Assembly.Load(string)"/>, not by referencing a type in it. That is
/// also why the WASM head must root it: <c>&lt;TrimmerRootAssembly Include="ABox.Api" /&gt;</c>. Without
/// the root, the IL linker drops the type-less assembly from a published build and the load below fails.
/// </remarks>
public sealed class DocCatalogProvider
{
    private const string AssemblyName = "ABox.Api";
    private const string ResourceName = "ABox.Api.doc-catalog.json";

    /// <summary>The parsed catalog. Read eagerly on construction so a missing/trimmed resource fails
    /// loud at startup rather than at first render.</summary>
    public DocCatalog Catalog { get; } = Load();

    internal static DocCatalog Load()
    {
        Assembly assembly;
        try
        {
            assembly = Assembly.Load(AssemblyName);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(TrimHint, ex);
        }

        var resource = assembly.GetManifestResourceNames().FirstOrDefault(n => n == ResourceName)
            ?? assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("doc-catalog.json", StringComparison.Ordinal))
            ?? throw new InvalidOperationException(TrimHint);

        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException(TrimHint);
        using var reader = new StreamReader(stream);
        return DocCatalog.Parse(reader.ReadToEnd());
    }

    private const string TrimHint =
        "The embedded 'ABox.Api.doc-catalog.json' resource could not be read from the ABox.Api assembly. " +
        "In a trimmed (published) Blazor WASM build the linker drops ABox.Api because it is a type-less " +
        "marker assembly; add <TrimmerRootAssembly Include=\"ABox.Api\" /> to the head project so the " +
        "assembly and its resource survive linking. Otherwise verify the ABox.Api package version ships " +
        "the catalog (0.0.2+).";
}
