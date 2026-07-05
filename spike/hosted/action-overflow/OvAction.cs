namespace ActionOverflow;

/// <summary>
/// The declarative item model — the action is described once and keeps the same label and effect
/// whether it renders as a row button or a menu item (the a11y invariant the research memo pins).
/// <paramref name="Pinned"/> actions never collapse into the menu.
/// </summary>
public sealed record OvAction(string Id, string Label, bool Pinned = false);
