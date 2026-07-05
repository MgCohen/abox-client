namespace ABox.Morph;

/// <summary>
/// A Morph <b>style</b> — a self-contained surface treatment, addressed as a token, not a matrix
/// coordinate. It bundles everything a <see cref="MorphSurface"/> needs to render: the material it
/// belongs to, its display <see cref="Name"/>, the CSS <see cref="CellClass"/> that carries its look,
/// its own <see cref="Transition"/> (tempo + choreography), and whether it needs a structural
/// <see cref="Structure"/> (the <see cref="MorphStructure.Aperture"/> floor + ring frame).
/// </summary>
/// <remarks>
/// <para>
/// A style belongs to exactly one material, so <b>a style implies its material</b> — there is no
/// independent "(material, style)" pair to validate. Each material owns a free-form namespace of its
/// own styles (<see cref="Neu"/>, <see cref="Glass"/>); style names do not have to match across
/// materials, and there is no shared style enum. This replaces the old sparse (material × style)
/// catalog + <c>EnsureStyle</c> — an illegal pair is now unrepresentable, because you can only name a
/// style that exists (see <c>docs/morph-per-material-styles-plan.md</c>).
/// </para>
/// <para>
/// The name is deliberately non-load-bearing: the engine reads only the injected CSS vars and the
/// <c>.morph-item</c> geometry, never the style. Adding a style is a token here plus its CSS cell —
/// no engine code moves.
/// </para>
/// </remarks>
/// <param name="Material">The material this style is rendered in — implied by the token, not a peer axis.</param>
/// <param name="Name">The style's short display name (e.g. "raised", "floaty"), shown in the gallery.</param>
/// <param name="CellClass">The Tier-3 CSS class that carries this style's look (e.g. <c>neu-raised</c>, <c>glass-floaty</c>).</param>
/// <param name="Transition">This style's own durations / eases / stagger — it carries its tempo, no external lookup.</param>
/// <param name="Structure">The structural shell the surface renders. <see cref="MorphStructure.Flat"/> for a plain surface; <see cref="MorphStructure.Aperture"/> for the iris floor + ring frame.</param>
public sealed record MorphStyle(
    MorphMaterial Material,
    string Name,
    string CellClass,
    TransitionDefinition Transition,
    MorphStructure Structure = MorphStructure.Flat);

/// <summary>
/// The structural shell a <see cref="MorphStyle"/> renders inside <see cref="MorphSurface"/>. A
/// material-neutral primitive owned by the surface (its CSS lives in <c>Surface/aperture.css</c>),
/// not by any material: a style of any material opts into it and re-skins the frame's layers through
/// its own cell class (e.g. neu's <see cref="Neu.Cutout"/> and glass's <see cref="Glass.Well"/> are
/// two styles that both use <see cref="Aperture"/>).
/// </summary>
public enum MorphStructure
{
    /// <summary>A plain surface — children render directly on the <c>.morph-item</c> host.</summary>
    Flat,

    /// <summary>The iris aperture: children ride an inner <c>.aperture-floor</c>, behind an <c>.aperture-ring</c> bevel, that irises open/closed.</summary>
    Aperture,
}
