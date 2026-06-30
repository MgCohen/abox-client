namespace ABox.Morph;

/// <summary>
/// A Morph <b>material</b> — a named rendering vocabulary (static look <i>and</i> enter/exit motion)
/// that a surface <see cref="MorphStyle"/> is rendered in. The material is the axis orthogonal to
/// style: "raised" is the shape, the material is what it is made of.
/// </summary>
/// <remarks>
/// <see cref="Neumorphic"/> is the look every Morph surface has always had, now named explicitly
/// (see <c>docs/morph-material-style-proposal.md</c>). It is the enum's default (value 0) on
/// purpose: a surface with no material in scope resolves to it, which is why the axis is
/// back-compatible and invisible unless a second material is selected. <see cref="Glass"/> is the
/// second material — a translucent, backdrop-blurred frosted pane; it re-skins the same Raised and
/// Cutout styles through the role-token + <c>mat-*</c>-class seam, touching no engine code.
/// <para>
/// Each material offers only the styles that make sense for it (a catalog, not a forced full
/// matrix): a (material, style) pair the material does not offer fails loud at resolve — the same
/// contract <see cref="MorphOptions.Resolve"/> uses for transitions. Glass omits Inset (a recessed
/// frosted well is a weak idiom); requesting it throws.
/// </para>
/// </remarks>
public enum MorphMaterial
{
    Neumorphic,
    Glass,
}

internal static class MorphMaterialExtensions
{
    /// <summary>
    /// The material's short prefix — the first half of every <i>cell</i> class it forms with a style
    /// (<c>{prefix}-{style}</c>, e.g. <c>neu-raised</c>, <c>glass-cutout</c>). The (material, style)
    /// cell is the unit of CSS implementation (<c>docs/morph-material-style-proposal.md</c> §5): the
    /// style component stamps this class onto the surface, and the cell's look + motion lives under it.
    /// Two materials' cells of the same style are <b>peers</b> — same style <i>name</i>, disjoint
    /// classes, no shared base and no cross-reference.
    /// </summary>
    public static string CellPrefix(this MorphMaterial material) => material switch
    {
        MorphMaterial.Neumorphic => "neu",
        MorphMaterial.Glass => "glass",
        _ => throw new ArgumentOutOfRangeException(nameof(material), material, "Unknown Morph material."),
    };

    /// <summary>
    /// The cell class for this material rendered in the given <paramref name="style"/> — the
    /// <c>{prefix}-{style}</c> join of <see cref="CellPrefix"/> and the style's name. Stamped by the
    /// style component onto the surface; the matching CSS cell (e.g. <c>glass-raised</c>) carries its
    /// look and motion.
    /// </summary>
    public static string CellClass(this MorphMaterial material, string style) => $"{material.CellPrefix()}-{style}";

    /// <summary>
    /// The host class that binds this material's shared surface <i>role tokens</i> (Tier 2, see
    /// <c>Material/mat-*.css</c>) — <c>mat-{prefix}</c>. Stamped onto the <c>.morph-item</c> by
    /// <c>MorphShape</c> alongside the cell class; a cell reads the role tokens the material binds here.
    /// </summary>
    public static string CssClass(this MorphMaterial material) => $"mat-{material.CellPrefix()}";

    /// <summary>
    /// The registry key a per-material <i>tempo</i> override is stored under (proposal §7.1): the
    /// material's prefix joined to the style name with a slash, e.g. <c>glass/raised</c>. The
    /// separator (<c>/</c>) keeps it distinct from the cell class (<see cref="CellClass"/>,
    /// <c>glass-raised</c>), so a transition key and a CSS class never collide.
    /// <see cref="MorphOptions.Resolve(MorphMaterial, string)"/> looks here first and falls back to
    /// the bare style key — most materials register no override and reuse the style tempo.
    /// </summary>
    public static string TransitionKey(this MorphMaterial material, string style) => $"{material.CellPrefix()}/{style}";
}
