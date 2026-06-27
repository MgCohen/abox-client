using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ABox.Morph;
using ABox.Client.Ui.Core.Auth;
using ABox.Client.Ui.Core.Data;
using ABox.Client.Ui.Core.Theme;
using ABox.Client.Ui.Features.Agents;
using ABox.Client.Ui.Features.Docs;
using ABox.Client.Ui.Features.Inbox;
using ABox.Client.Ui.Features.Kpis;
using ABox.Client.Ui.Features.Projects;
using ABox.Client.Ui.Features.Tasks;

namespace ABox.Client.Ui;

/// <summary>
/// Composition root for the shared ABox client UI, and the stable assembly marker the
/// heads point <c>Router.AdditionalAssemblies</c> at. <see cref="AddAboxClientUi"/>
/// registers the server <see cref="HttpClient"/> (the only per-head difference is its
/// base address), composes each feature's own registration, and wires Morph. As the
/// composition root it is allowed to reference every feature — the slice-isolation rule
/// governs <c>Core</c> and the feature slices, not here.
/// </summary>
public static class AboxClientUi
{
    public static IServiceCollection AddAboxClientUi(this IServiceCollection services, Uri hostBaseAddress)
        => services.AddAboxClientUi(() => hostBaseAddress);

    /// <summary>
    /// As <see cref="AddAboxClientUi(IServiceCollection, Uri)"/>, but the base address is
    /// resolved when the <see cref="HttpClient"/> is first constructed rather than captured up
    /// front. Lets a head decide the address after the host is built (e.g. the web head reading a
    /// localStorage override), while the simple <see cref="Uri"/> overload stays available for the
    /// heads that know it statically.
    /// </summary>
    /// <param name="messageHandlerFactory">
    /// Optional per-head <see cref="HttpMessageHandler"/> for the server <see cref="HttpClient"/>.
    /// The web head supplies one that opts API calls into credentialed cross-origin requests so the
    /// Cloudflare Access cookie rides along (gating — <c>docs/auth-phase1-gating.md</c>); other
    /// heads pass none and get the default handler.
    /// </param>
    public static IServiceCollection AddAboxClientUi(
        this IServiceCollection services,
        Func<Uri> hostBaseAddressProvider,
        Func<HttpMessageHandler>? messageHandlerFactory = null)
    {
        services.AddScoped(_ =>
        {
            var http = messageHandlerFactory is null
                ? new HttpClient()
                : new HttpClient(messageHandlerFactory());
            http.BaseAddress = hostBaseAddressProvider();
            return http;
        });

        // Gating seam (docs/auth-phase1-gating.md): default to "no gate" so heads without
        // browser-cookie auth show no login UI. The web head replaces this before this call.
        services.TryAddScoped<IAccessAuth, AlwaysAuthenticated>();

        // The shared server-read cache (keyed, deduped, stale-while-revalidate). Singleton so
        // every feature/widget shares one cache + one in-flight request per key.
        services.AddSingleton<ApiQuery>();

        // Theme mode (light/dark/system): persists the choice + applies the data-theme attribute.
        services.AddScoped<ThemeService>();

        // Each feature registers its own services (Morph's AddRaised/AddInset pattern).
        services.AddProjects();
        services.AddKpis();
        services.AddTasks();
        services.AddAgents();
        services.AddInbox();
        services.AddDocs();

        // Morph surfaces/transitions (same tuning across heads).
        services.AddMorph(o => { o.LoadTimeout = 1500; o.SwapDelay = 0; });

        return services;
    }
}
