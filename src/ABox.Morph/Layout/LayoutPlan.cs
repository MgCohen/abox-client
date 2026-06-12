namespace ABox.Morph;

// Phase of an item across a layout transition. Promoted from a private nested enum on MorphLayout
// so the planner below — and its tests — can share it.
//   Move  = a survivor relocating via FLIP (no appearance change, rides on top)
//   Enter = a newcomer extruding in;  Leave = a departed item melting out, pinned at its old box
//   Idle  = the settled rest state (not produced by the planner; set at settle)
internal enum ItemPhase { Idle, Move, Enter, Leave }

internal readonly record struct PlanStep(string Key, ItemPhase Phase);

// The pure heart of a layout transition: given the keys currently shown (in render order) and the
// keys desired next, decide each item's phase. Persisting keys Move, newcomers Enter — both in
// desired order; departed keys Leave, appended in their original (live) order so they melt where
// they were. No DOM, no JS, no generics — deterministic and unit-testable. The component owns the
// impure rest: measuring FIRST rects, re-attaching TItem, pinning leavers, and rendering.
internal static class LayoutPlan
{
    public static List<PlanStep> Compute(IReadOnlyList<string> live, IReadOnlyList<string> desired)
    {
        var liveSet = new HashSet<string>(live);
        var desiredSet = new HashSet<string>(desired);

        var steps = new List<PlanStep>(desired.Count + live.Count);
        foreach (var key in desired)
            steps.Add(new PlanStep(key, liveSet.Contains(key) ? ItemPhase.Move : ItemPhase.Enter));
        foreach (var key in live)
            if (!desiredSet.Contains(key))
                steps.Add(new PlanStep(key, ItemPhase.Leave));
        return steps;
    }
}
