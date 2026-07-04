using Microsoft.Extensions.DependencyInjection;

namespace ABox.Morph;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Morph engine services: <see cref="MorphInterop"/> and a configured
    /// <see cref="MorphOptions"/>. Styles carry their own look + motion as <see cref="MorphStyle"/>
    /// tokens (<see cref="Neu"/>, <see cref="Glass"/>), so there is nothing per-style or per-material
    /// to register — adding a style is a token plus its CSS cell, not a DI entry.
    /// </summary>
    public static IServiceCollection AddMorph(this IServiceCollection services, Action<MorphOptions>? configure = null)
        => services.ConfigureMorph(configure);

    public static IServiceCollection ConfigureMorph(this IServiceCollection services, Action<MorphOptions>? configure)
    {
        services.AddScoped<MorphInterop>();
        services.AddSingleton(_ =>
        {
            var options = new MorphOptions();
            configure?.Invoke(options);
            return options;
        });
        return services;
    }
}
