using ABox.Morph;

namespace ABox.Morph.Tests;

public class LayoutPlanTests
{
    private static string[] K(string s) => s.Length == 0 ? [] : s.Split(' ');
    private static (string, ItemPhase)[] Steps(IEnumerable<PlanStep> p) => p.Select(x => (x.Key, x.Phase)).ToArray();

    [Fact]
    public void Reorder_all_survivors_move()
    {
        Assert.Equal(
            [("C", ItemPhase.Move), ("B", ItemPhase.Move), ("A", ItemPhase.Move)],
            Steps(LayoutPlan.Compute(K("A B C"), K("C B A"))));
    }

    [Fact]
    public void New_keys_enter_in_desired_order()
    {
        Assert.Equal(
            [("A", ItemPhase.Move), ("X", ItemPhase.Enter), ("Y", ItemPhase.Enter)],
            Steps(LayoutPlan.Compute(K("A"), K("A X Y"))));
    }

    [Fact]
    public void Departed_keys_leave_appended_in_live_order()
    {
        Assert.Equal(
            [("B", ItemPhase.Move), ("A", ItemPhase.Leave), ("C", ItemPhase.Leave)],
            Steps(LayoutPlan.Compute(K("A B C"), K("B"))));
    }

    [Fact]
    public void Mixed_move_enter_leave()
    {
        Assert.Equal(
            [("C", ItemPhase.Move), ("D", ItemPhase.Enter), ("A", ItemPhase.Leave), ("B", ItemPhase.Leave)],
            Steps(LayoutPlan.Compute(K("A B C"), K("C D"))));
    }

    [Fact]
    public void Empty_desired_leaves_everything_in_live_order()
    {
        Assert.Equal(
            [("A", ItemPhase.Leave), ("B", ItemPhase.Leave)],
            Steps(LayoutPlan.Compute(K("A B"), K(""))));
    }

    [Fact]
    public void Empty_live_enters_everything_in_desired_order()
    {
        Assert.Equal(
            [("A", ItemPhase.Enter), ("B", ItemPhase.Enter)],
            Steps(LayoutPlan.Compute(K(""), K("A B"))));
    }
}
