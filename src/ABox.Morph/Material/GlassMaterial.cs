using Microsoft.Extensions.DependencyInjection;

namespace ABox.Morph;

/// <summary>
/// The <see cref="MorphMaterial.Glass"/> material — a translucent, backdrop-blurred frosted pane
/// with a bright rim and a floating drop shadow. Its look and motion live in
/// <c>Material/mat-glass.css</c> (scoped <c>.mat-glass.neu-*</c>), re-skinning the same style
/// components; its palette tokens (<c>--glass-*</c>) are theme-defined (light/dark) so dark mode is
/// a token swap, like neumorphic.
/// </summary>
/// <remarks>
/// Offers Raised (a frosted floating pane) and Cutout (a frosted floor), <b>not</b> Inset — a
/// recessed frosted well is a weak idiom, so the catalog omits it and a glass Inset fails loud.
/// Glass reads as glass only over texture (a cut-out floor, gradient, image): over a flat fill the
/// blur has nothing to bite on (proposal §10).
/// </remarks>
public static class GlassMaterial
{
    public static readonly MaterialCatalogEntry Catalog = new(
        MorphMaterial.Glass,
        new[] { RaisedStyle.Name, CutoutStyle.Name });

    public static IServiceCollection AddGlass(this IServiceCollection services) =>
        services.AddMaterial(Catalog);
}
