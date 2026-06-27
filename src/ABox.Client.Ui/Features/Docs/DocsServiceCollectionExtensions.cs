using Microsoft.Extensions.DependencyInjection;

namespace ABox.Client.Ui.Features.Docs;

public static class DocsServiceCollectionExtensions
{
    // The Docs slice owns its registration, composed by AboxClientUi.AddAboxClientUi. The catalog
    // provider is a singleton — the catalog is immutable and compiled-in, so it parses once.
    public static IServiceCollection AddDocs(this IServiceCollection services) =>
        services.AddSingleton<DocCatalogProvider>();
}
