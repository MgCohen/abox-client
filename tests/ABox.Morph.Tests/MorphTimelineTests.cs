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
}
