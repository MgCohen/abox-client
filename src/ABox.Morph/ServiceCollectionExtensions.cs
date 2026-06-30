using Microsoft.Extensions.DependencyInjection;

namespace ABox.Morph;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMorph(this IServiceCollection services, Action<MorphOptions>? configure = null)
        => services
            .AddRaised()
            .AddInset()
            .AddCutout()
            .AddNeumorphic()
            .AddGlass()
            .ConfigureMorph(configure);

    public static IServiceCollection AddTransition(this IServiceCollection services, TransitionDefinition transition)
        => services.AddSingleton(transition);

    /// <summary>
    /// Registers a per-material <i>tempo</i> override for one style (proposal §7.1). The
    /// <paramref name="transition"/>'s <see cref="TransitionDefinition.Name"/> is the style name; it
    /// is re-keyed under the composite material/style key so
    /// <see cref="MorphOptions.Resolve(MorphMaterial, string)"/> prefers it for this material and
    /// every other material still falls back to the style default. Optional — a material that wants
    /// the style's own tempo registers nothing.
    /// </summary>
    public static IServiceCollection AddMaterialTransition(this IServiceCollection services, MorphMaterial material, TransitionDefinition transition)
        => services.AddTransition(transition with { Name = material.TransitionKey(transition.Name) });

    public static IServiceCollection AddMaterial(this IServiceCollection services, MaterialCatalogEntry material)
        => services.AddSingleton(material);

    public static IServiceCollection ConfigureMorph(this IServiceCollection services, Action<MorphOptions>? configure)
    {
        services.AddScoped<MorphInterop>();
        services.AddSingleton(sp =>
        {
            var options = new MorphOptions(sp.GetServices<TransitionDefinition>(), sp.GetServices<MaterialCatalogEntry>());
            configure?.Invoke(options);
            return options;
        });
        return services;
    }
}
