using Microsoft.Extensions.DependencyInjection;

namespace ABox.Client.Ui.Features.Inbox;

public static class InboxServiceCollectionExtensions
{
    // The Inbox slice owns its registration (the typed API client), composed by
    // AboxClientUi.AddAboxClientUi — feature wiring stays inside the feature.
    public static IServiceCollection AddInbox(this IServiceCollection services) =>
        services.AddScoped<InboxApiClient>();
}
