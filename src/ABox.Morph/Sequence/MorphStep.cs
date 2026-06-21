namespace ABox.Morph;

// One entry in a sequence timeline. Two flavours share the type:
//   • a named step — `new MorphStep("header")` — a slot that one or more shapes opt into via
//     Step="header". Many shapes can share a key (a group); the key appears once here.
//   • a Wait — `MorphStep.Wait(1000)` — a pure gap that advances the auto-chain cursor without
//     animating anything (the "wait a second" between steps).
//
// Timing is resolved by MorphTimeline:
//   At   — pins this step's start (ms), overriding the auto-chain cursor for exact/overlapping control.
//   Hold — how long (ms) until the NEXT step auto-chains after this one starts; for a Wait, the gap
//          length. Null on a named step → MorphOptions.SequenceStepMs (the default cadence).
public sealed record MorphStep
{
    public string? Key { get; init; }
    public int? At { get; init; }
    public int? Hold { get; init; }

    public MorphStep(string key, int? at = null, int? hold = null)
    {
        // Guard the non-null contract: `new MorphStep(null!)` would otherwise read as a Wait
        // (Key is null) but with no gap, and be silently dropped from the timeline.
        ArgumentNullException.ThrowIfNull(key);
        (Key, At, Hold) = (key, at, hold);
    }

    private MorphStep(int wait) => Hold = wait;

    // A pure gap in the timeline — no key, no animation; just advances the cursor by `ms`.
    public static MorphStep Wait(int ms) => new(wait: ms);

    internal bool IsWait => Key is null;
}
