namespace ABox.Morph;

/// <summary>
/// A Morph <b>material</b> — the substrate a style is made of (its base look/behaviour and a Tier-2
/// token vocabulary), and the owner of a namespace of styles. Materials are a closed first-party set;
/// each owns its own free-form styles (<see cref="Neu"/>, <see cref="Glass"/>) rather than sharing a
/// cross-material style axis.
/// </summary>
/// <remarks>
/// <see cref="Neumorphic"/> is the look every Morph surface has always had, now named explicitly. It
/// is the enum's default (value 0) on purpose: the library-default style (<see cref="Neu.Raised"/>) is
/// neumorphic, so a screen that selects no style renders as it always did. <see cref="Glass"/> is the
/// second material — a translucent, backdrop-blurred frosted pane. A material only stamps its Tier-2
/// role-token class (<c>mat-*</c>) onto the host; the style token supplies the cell class and motion.
/// </remarks>
public enum MorphMaterial
{
    Neumorphic,
    Glass,
}

internal static class MorphMaterialExtensions
{
    /// <summary>
    /// The material's short prefix (<c>neu</c> / <c>glass</c>) — used to build its role-token class
    /// (<see cref="CssClass"/>, <c>mat-{prefix}</c>). Cell classes follow the same <c>{prefix}-*</c>
    /// naming convention but are carried verbatim on each <see cref="MorphStyle"/> token, not derived here.
    /// </summary>
    public static string CellPrefix(this MorphMaterial material) => material switch
    {
        MorphMaterial.Neumorphic => "neu",
        MorphMaterial.Glass => "glass",
        _ => throw new ArgumentOutOfRangeException(nameof(material), material, "Unknown Morph material."),
    };

    /// <summary>
    /// The host class binding this material's shared surface <i>role tokens</i> (Tier 2, see
    /// <c>Material/mat-*.css</c>) — <c>mat-{prefix}</c>. Stamped onto the <c>.morph-item</c> by
    /// <c>MorphShape</c> alongside the style's cell class; a cell reads the role tokens the material binds here.
    /// </summary>
    public static string CssClass(this MorphMaterial material) => $"mat-{material.CellPrefix()}";
}
