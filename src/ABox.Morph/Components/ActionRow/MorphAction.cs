namespace ABox.Morph;

/// <summary>
/// The declarative item model of <see cref="MorphActionRow"/> — an action is described once and
/// keeps the same label and effect whether it renders as a row button or a menu item (the APG
/// invariant: an action's accessible name must not change with its rendering).
/// </summary>
/// <param name="Id">Stable, row-unique key — the engine tracks visibility by it.</param>
/// <param name="Label">The visible text, in both renderings.</param>
/// <param name="Pinned">A pinned action collapses last: it takes fit-budget before any unpinned
/// action regardless of order. A priority, not physics — in a slot too tight even for it, it
/// still collapses rather than paint clipped.</param>
public sealed record MorphAction(string Id, string Label, bool Pinned = false);
