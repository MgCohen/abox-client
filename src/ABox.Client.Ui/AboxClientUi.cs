using Microsoft.Extensions.DependencyInjection;
using ABox.Morph;
using ABox.Client.Ui.Features.Projects;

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
    {
        services.AddScoped(_ => new HttpClient { BaseAddress = hostBaseAddress });

        // Each feature registers its own services (Morph's AddRaised/AddInset pattern).
        services.AddProjects();

        // Morph surfaces/transitions (same tuning across heads).
        services.AddMorph(o => { o.LoadTimeout = 1500; o.SwapDelay = 0; });

        return services;
    }
}
