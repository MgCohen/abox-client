using Microsoft.Extensions.DependencyInjection;

namespace ABox.Client.Ui.Features.Projects;

public static class ProjectsServiceCollectionExtensions
{
    // The Projects slice owns its registration (the typed API client). Composed by
    // AboxClientUi.AddAboxClientUi — keeps feature wiring inside the feature, never in a head.
    public static IServiceCollection AddProjects(this IServiceCollection services) =>
        services.AddScoped<ProjectsApiClient>();
}
