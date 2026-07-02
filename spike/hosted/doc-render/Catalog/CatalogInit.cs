namespace DocRender.Catalog;

/// <summary>
/// Idempotent one-time load of the doc-engine catalog (the published <c>ABox.Api</c> contract) into
/// the parser's static resolvers. As an app the spike did this in <c>Program.cs</c> before the first
/// render; hosted inside the demo there is no <c>Program.cs</c> we own, so the spike self-initialises
/// lazily on first render instead — <see cref="Layout.MainLayout"/> calls this in <c>OnInitialized</c>,
/// which runs before any spike page composes a document. WASM is single-threaded, so a plain guard is
/// enough; the load is cheap (one embedded-resource parse) and safe to call repeatedly.
/// </summary>
public static class CatalogInit
{
    private static bool _loaded;

    public static void EnsureLoaded()
    {
        if (_loaded) return;
        var catalog = DocCatalogProvider.Load();
        BlockCatalog.LoadFrom(catalog);
        DoctypeCatalog.LoadFrom(catalog);
        _loaded = true;
    }
}
