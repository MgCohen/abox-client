using Microsoft.Extensions.DependencyInjection;

namespace ABox.Morph;

/// <summary>
/// The <see cref="MorphMaterial.Neumorphic"/> material — soft extruded/recessed surfaces lit by a
/// dual shadow pair. The default material; its look and <c>--lift</c> motion live in the style CSS
/// (<c>Styles/*</c>) and its role-token binding in <c>Material/mat-neu.css</c>. It offers every
/// style — Raised, Inset, and Cutout.
/// </summary>
public static class NeumorphicMaterial
{
    public static readonly MaterialCatalogEntry Catalog = new(
        MorphMaterial.Neumorphic,
        new[] { RaisedStyle.Name, InsetStyle.Name, CutoutStyle.Name });

    public static IServiceCollection AddNeumorphic(this IServiceCollection services) =>
        services.AddMaterial(Catalog);
}
