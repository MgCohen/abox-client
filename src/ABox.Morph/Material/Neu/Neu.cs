namespace ABox.Morph;

/// <summary>
/// The <b>Neumorphic</b> material's style namespace — soft extruded/recessed surfaces lit by a dual
/// shadow pair. The default material; its styles are what every Morph surface rendered before a
/// second material existed. Neu owns three styles, one file each under <c>Styles/</c>:
/// <see cref="Raised"/>, <see cref="Inset"/>, and <see cref="Cutout"/> (which opts into the shared
/// <see cref="MorphStructure.Aperture"/> structure).
/// </summary>
/// <remarks>
/// A <c>partial</c> class: each style contributes its token and its own <see cref="TransitionDefinition"/>
/// from its own file (<c>Styles/Raised/Raised.cs</c> …), co-located with that style's CSS look
/// (<c>raised.css</c>) and motion (<c>raised.motion.css</c>). No shared tempo — every style owns its
/// motion, free to diverge. Looks are keyed by each token's <see cref="MorphStyle.CellClass"/>.
/// </remarks>
public static partial class Neu { }
