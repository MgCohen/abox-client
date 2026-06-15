using Microsoft.Extensions.DependencyInjection;

namespace ABox.Client.Ui.Features.Agents;

public static class AgentsServiceCollectionExtensions
{
    public static IServiceCollection AddAgents(this IServiceCollection services) =>
        services.AddScoped<AgentsApiClient>();
}
