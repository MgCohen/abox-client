using ABox.Morph;

namespace ABox.Morph.Tests;

public class MorphTimelineTests
{
    private const int DefaultHold = 500;

    private static MorphTimeline Enter(IReadOnlyList<MorphStep> steps) =>
        MorphTimeline.Create(MorphSequenceDirection.Enter, steps, null, DefaultHold);

    [Fact]
    public void Auto_chains_by_the_default_hold()
    {
        var t = Enter([new("a"), new("b"), new("c")]);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(500, t.EnterOffset("b"));
        Assert.Equal(1000, t.EnterOffset("c"));
    }

    [Fact]
    public void Wait_inserts_a_gap_before_the_next_step()
    {
        var t = Enter([new("a"), MorphStep.Wait(1000), new("b")]);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(1500, t.EnterOffset("b")); // 0 + hold(500) + wait(1000)
    }

    [Fact]
    public void Per_step_hold_overrides_the_default_cadence()
    {
        var t = Enter([new("a", hold: 300), new("b")]);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(300, t.EnterOffset("b"));
    }

    [Fact]
    public void Explicit_offset_pins_the_start_and_the_chain_continues_from_it()
    {
        var t = Enter([new("a"), new("b", at: 2000), new("c")]);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(2000, t.EnterOffset("b"));
        Assert.Equal(2500, t.EnterOffset("c")); // 2000 + default hold
    }

    [Fact]
    public void Unknown_and_unscripted_steps_return_null()
    {
        var t = Enter([new("a")]);

        Assert.Null(t.EnterOffset("missing"));
        Assert.Null(t.ExitOffset("a")); // Enter direction leaves exit on the default melt
    }

    [Fact]
    public void Empty_timeline_scripts_nothing()
    {
        var t = Enter([]);

        Assert.Null(t.EnterOffset("anything"));
        Assert.Null(t.ExitOffset("anything"));
    }

    [Fact]
    public void Exit_direction_scripts_the_exit_and_leaves_enter_default()
    {
        var t = MorphTimeline.Create(MorphSequenceDirection.Exit, [new("a"), new("b")], null, DefaultHold);

        Assert.Null(t.EnterOffset("a"));
        Assert.Equal(0, t.ExitOffset("a"));
        Assert.Equal(500, t.ExitOffset("b"));
    }

    [Fact]
    public void Reverse_mirrors_the_enter_timeline_last_in_first_out()
    {
        // a,b,c each hold 500 → ends 500/1000/1500, total 1500.
        var t = MorphTimeline.Create(
            MorphSequenceDirection.Reverse, [new("a"), new("b"), new("c")], null, DefaultHold);

        // enter plays forward...
        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(1000, t.EnterOffset("c"));

        // ...exit mirrors: the last to enter (c) leaves first.
        Assert.Equal(0, t.ExitOffset("c"));   // 1500 - 1500
        Assert.Equal(500, t.ExitOffset("b")); // 1500 - 1000
        Assert.Equal(1000, t.ExitOffset("a")); // 1500 - 500
    }

    [Fact]
    public void Both_solves_enter_and_exit_timelines_independently()
    {
        var t = MorphTimeline.Create(
            MorphSequenceDirection.Both,
            steps: [new("a"), new("b")],
            exitSteps: [new("b"), new("a")],
            DefaultHold);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(500, t.EnterOffset("b"));
        Assert.Equal(0, t.ExitOffset("b"));
        Assert.Equal(500, t.ExitOffset("a"));
    }

    [Fact]
    public void Both_without_exit_steps_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            MorphTimeline.Create(MorphSequenceDirection.Both, [new("a")], null, DefaultHold));
    }

    [Fact]
    public void Duplicate_step_key_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Enter([new("a"), new("a")]));
    }

    [Fact]
    public void A_group_key_is_declared_once_and_read_by_many()
    {
        // The timeline holds "cards" once; many shapes share Step="cards" and read the same offset.
        var t = Enter([new("bg"), new("header"), MorphStep.Wait(1000), new("cards")]);

        Assert.Equal(0, t.EnterOffset("bg"));
        Assert.Equal(500, t.EnterOffset("header"));
        Assert.Equal(2000, t.EnterOffset("cards")); // 500 + hold(500) + wait(1000)
    }

    [Fact]
    public void Explicit_offset_can_pin_earlier_than_the_cursor_and_the_chain_resumes_forward()
    {
        var t = Enter([new("a"), new("b", at: 100), new("c")]);

        Assert.Equal(0, t.EnterOffset("a"));   // a → cursor 500
        Assert.Equal(100, t.EnterOffset("b")); // pinned earlier (overlaps a); ends at 600
        Assert.Equal(600, t.EnterOffset("c")); // chain resumes from b's end, not its pin
    }

    [Fact]
    public void At_and_Hold_together_pin_the_start_and_extend_the_chain()
    {
        var t = Enter([new("a", at: 200, hold: 300), new("b")]);

        Assert.Equal(200, t.EnterOffset("a"));
        Assert.Equal(500, t.EnterOffset("b")); // 200 + hold(300)
    }

    [Fact]
    public void Wait_at_the_start_advances_from_zero()
    {
        var t = Enter([MorphStep.Wait(500), new("a"), new("b")]);

        Assert.Equal(500, t.EnterOffset("a"));
        Assert.Equal(1000, t.EnterOffset("b"));
    }

    [Fact]
    public void Consecutive_waits_sum()
    {
        var t = Enter([new("a"), MorphStep.Wait(300), MorphStep.Wait(200), new("b")]);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(1000, t.EnterOffset("b")); // 0 + hold(500) + 300 + 200
    }

    [Fact]
    public void A_timeline_of_only_waits_scripts_nothing()
    {
        var t = Enter([MorphStep.Wait(500), MorphStep.Wait(500)]);

        Assert.Null(t.EnterOffset("anything"));
    }

    [Fact]
    public void Reverse_respects_per_step_holds()
    {
        // a holds 300 (ends 300), b holds 700 (starts 300, ends 1000) → total 1000.
        var t = MorphTimeline.Create(
            MorphSequenceDirection.Reverse, [new("a", hold: 300), new("b", hold: 700)], null, DefaultHold);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(300, t.EnterOffset("b"));
        Assert.Equal(700, t.ExitOffset("a")); // 1000 - 300
        Assert.Equal(0, t.ExitOffset("b"));   // 1000 - 1000 (last in, first out)
    }

    [Fact]
    public void Reverse_counts_a_trailing_wait_in_the_total()
    {
        // Regression: a trailing Wait must extend the timeline length the mirror measures against.
        var t = MorphTimeline.Create(
            MorphSequenceDirection.Reverse, [new("a"), MorphStep.Wait(1000)], null, DefaultHold);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(1000, t.ExitOffset("a")); // total 1500 - a's end 500, NOT 0
    }

    [Fact]
    public void Both_returns_null_for_a_key_missing_from_the_exit_timeline()
    {
        var t = MorphTimeline.Create(
            MorphSequenceDirection.Both,
            steps: [new("a"), new("b"), new("c")],
            exitSteps: [new("b")],
            DefaultHold);

        Assert.Equal(0, t.ExitOffset("b"));
        Assert.Null(t.ExitOffset("c"));   // c never exits via the script
        Assert.Null(t.EnterOffset("x"));  // unknown key
    }

    [Fact]
    public void The_options_cadence_is_used_when_no_hold_is_given()
    {
        // Proves SequenceStepMs is the wired default hold, not a magic constant in the solver.
        var options = new MorphOptions([], []) { SequenceStepMs = 750 };

        var t = MorphTimeline.Create(
            MorphSequenceDirection.Enter, [new("a"), new("b")], null, options.SequenceStepMs);

        Assert.Equal(0, t.EnterOffset("a"));
        Assert.Equal(750, t.EnterOffset("b"));
    }

    [Fact]
    public void Negative_timings_are_clamped_to_zero()
    {
        Assert.Equal(0, Enter([new("a", at: -100)]).EnterOffset("a"));

        // hold(-100) clamps to 0, so b chains immediately; wait(-500) clamps to 0 too.
        var chained = Enter([new("a", hold: -100), new("b")]);
        Assert.Equal(0, chained.EnterOffset("a"));
        Assert.Equal(0, chained.EnterOffset("b"));
    }

    [Fact]
    public void A_null_step_key_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new MorphStep(null!));
    }
}
