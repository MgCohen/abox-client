namespace ABox.Morph;

// The resolved coordinator a MorphSequence cascades down to its shapes. It turns a declared
// MorphStep[] + direction into per-step start offsets (ms) for the enter and/or exit phases, and
// a tagged shape reads its offset to emit --seq-enter / --seq-exit. A null result means "this
// phase isn't scripted for this step" → the shape emits nothing → the default formula stands.
//
// Pure and deterministic: no DOM, no JS, no Blazor. The component owns the impure rest (cascading
// this, reading Options.SequenceStepMs, emitting the inline style). See
// docs/morph/morph-sequence-storyboard.md.
public sealed class MorphTimeline
{
    private readonly IReadOnlyDictionary<string, int>? _enter;
    private readonly IReadOnlyDictionary<string, int>? _exit;

    private MorphTimeline(IReadOnlyDictionary<string, int>? enter, IReadOnlyDictionary<string, int>? exit) =>
        (_enter, _exit) = (enter, exit);

    // The enter-phase start offset (ms) for a step, or null when the enter phase isn't scripted
    // for it (unknown key, or a direction that leaves enter on the default entrance).
    public int? EnterOffset(string step) => Lookup(_enter, step);

    // The exit-phase start offset (ms) for a step, or null when the exit phase isn't scripted.
    public int? ExitOffset(string step) => Lookup(_exit, step);

    private static int? Lookup(IReadOnlyDictionary<string, int>? map, string step) =>
        map is not null && map.TryGetValue(step, out var value) ? value : null;

    // Build the timeline for a screen. `steps` is the primary (enter, or for Direction.Exit the
    // exit) sequence; `exitSteps` is only consulted for Direction.Both. `defaultHold` is the
    // auto-chain cadence (MorphOptions.SequenceStepMs) used when a step sets no Hold.
    public static MorphTimeline Create(
        MorphSequenceDirection direction,
        IReadOnlyList<MorphStep> steps,
        IReadOnlyList<MorphStep>? exitSteps,
        int defaultHold)
    {
        ArgumentNullException.ThrowIfNull(steps);

        var forward = Solve(steps, defaultHold);

        return direction switch
        {
            MorphSequenceDirection.Enter => new MorphTimeline(forward.Starts, null),
            MorphSequenceDirection.Exit => new MorphTimeline(null, forward.Starts),
            MorphSequenceDirection.Reverse => new MorphTimeline(forward.Starts, Mirror(forward)),
            MorphSequenceDirection.Both => new MorphTimeline(
                forward.Starts,
                Solve(
                    exitSteps ?? throw new ArgumentException(
                        "MorphSequenceDirection.Both needs an ExitSteps timeline; " +
                        "use Reverse to mirror the enter timeline instead.",
                        nameof(exitSteps)),
                    defaultHold).Starts),
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
    }

    // Walk the steps, threading an auto-chain cursor: each named step starts at its At override or
    // the cursor, then pushes the cursor to start + hold; a Wait just advances the cursor. Starts
    // is the offset map; Ends (start + hold) feeds the reverse mirror; Total is the timeline length.
    private static Plan Solve(IReadOnlyList<MorphStep> steps, int defaultHold)
    {
        var starts = new Dictionary<string, int>();
        var ends = new Dictionary<string, int>();
        var cursor = 0;
        var total = 0;

        foreach (var step in steps)
        {
            if (step.IsWait)
            {
                cursor += Math.Max(0, step.Hold ?? 0);
                total = Math.Max(total, cursor); // a trailing Wait still extends the timeline length
                continue;
            }

            var key = step.Key!;
            var start = Math.Max(0, step.At ?? cursor);
            var hold = Math.Max(0, step.Hold ?? defaultHold);

            if (!starts.TryAdd(key, start))
                throw new ArgumentException(
                    $"Duplicate step key '{key}' in the sequence timeline. Each step name appears " +
                    "once; many shapes can share it via Step=\"...\".",
                    nameof(steps));

            ends[key] = start + hold;
            cursor = start + hold;
            total = Math.Max(total, cursor);
        }

        return new Plan(starts, ends, total);
    }

    // Reverse: a step exits at total - (its enter end), so the last thing to finish entering is
    // the first to start leaving. Clamped at 0 so an overshooting hold can't yield a negative delay.
    private static Dictionary<string, int> Mirror(Plan plan)
    {
        var exit = new Dictionary<string, int>(plan.Ends.Count);
        foreach (var (key, end) in plan.Ends)
            exit[key] = Math.Max(0, plan.Total - end);
        return exit;
    }

    private readonly record struct Plan(
        Dictionary<string, int> Starts,
        Dictionary<string, int> Ends,
        int Total);
}
