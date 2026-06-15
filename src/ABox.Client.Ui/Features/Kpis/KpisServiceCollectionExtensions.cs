using Microsoft.Extensions.DependencyInjection;

namespace ABox.Client.Ui.Features.Kpis;

public static class KpisServiceCollectionExtensions
{
    public static IServiceCollection AddKpis(this IServiceCollection services) =>
        services.AddScoped<KpisApiClient>();
}
