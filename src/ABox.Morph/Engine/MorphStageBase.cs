using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace ABox.Morph;

public abstract class MorphStageBase : ComponentBase, IDisposable
{
    [Inject] protected MorphOptions Options { get; set; } = default!;
    [Inject] protected MorphInterop Interop { get; set; } = default!;

    protected MorphPhase Phase { get; private set; } = MorphPhase.Idle;
    protected Exception? LoadError { get; private set; }

    protected MorphStageContext RootContext { get; }
    protected int MaxDepth { get; private set; }
    protected ElementReference StageElement { get; set; }

    private readonly PhaseCompletion _completion = new();
    private readonly CancellationTokenSource _cts = new();

    protected MorphStageBase() => RootContext = new MorphStageContext(0, ReportDepth);

    private void ReportDepth(int depth)
    {
        if (depth <= MaxDepth)
            return;

        MaxDepth = depth;
        StateHasChanged();
    }

    protected string DataPhase => Phase switch
    {
        MorphPhase.Exiting => "exit",
        MorphPhase.Flattening => "flatten",
        MorphPhase.Pre => "pre",
        MorphPhase.Entering => "enter",
        MorphPhase.Rising => "rise",
        _ => string.Empty,
    };

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_cts.IsCancellationRequested || !_completion.TryBeginWait(out var generation))
            return;

        try
        {
            await Interop.WaitForAnimationsAsync(StageElement).WaitAsync(_cts.Token);
        }
        catch (JSException)
        {
            // AbortError: the phase was superseded mid-flight; the generation check discards it.
        }
        catch (OperationCanceledException)
        {
            return;   // disposed mid-wait — drop the continuation without completing the phase
        }

        _completion.CompleteIfCurrent(generation);
    }

    protected async Task<bool> RunPhaseAsync(MorphPhase phase)
    {
        if (_cts.IsCancellationRequested)
            return false;

        var (generation, completion) = _completion.Begin();
        Phase = phase;
        StateHasChanged();

        if (!Options.ReducedMotion)
        {
            try
            {
                await completion.WaitAsync(_cts.Token);
            }
            catch (OperationCanceledException)
            {
                return false;   // disposed mid-phase — abandon without settling
            }
        }

        if (!_completion.IsCurrent(generation))
            return false;

        _completion.Clear();
        return true;
    }

    protected async Task InitialAsync(Func<Task>? load, Action setCurrent)
    {
        LoadError = null;
        setCurrent();
        var loading = load?.Invoke() ?? Task.CompletedTask;

        if (loading.IsCompleted)
        {
            if (await RunPhaseAsync(MorphPhase.Entering))
                Settle();
            return;
        }

        Phase = MorphPhase.Pre;
        StateHasChanged();
        if (!await AwaitLoadAsync(loading))
        {
            await RecoverAsync();
            return;
        }

        if (await RunPhaseAsync(MorphPhase.Rising))
            Settle();
    }

    protected async Task<MorphTransitionOutcome> ReloadAsync(Func<Task>? load, Action swap)
    {
        LoadError = null;
        var loading = load?.Invoke() ?? Task.CompletedTask;

        if (loading.IsCompleted)
        {
            if (!await RunPhaseAsync(MorphPhase.Exiting))
                return MorphTransitionOutcome.Superseded;
            swap();
            ResetDepth();
            await HoldAtEmptyAsync();
            if (await RunPhaseAsync(MorphPhase.Entering))
                Settle();
            return MorphTransitionOutcome.Completed;
        }

        if (!await RunPhaseAsync(MorphPhase.Flattening))
            return MorphTransitionOutcome.Superseded;

        Phase = MorphPhase.Pre;
        StateHasChanged();
        if (!await AwaitLoadAsync(loading))
        {
            await RecoverAsync();
            return MorphTransitionOutcome.LoadFailed;
        }

        swap();
        ResetDepth();
        await HoldAtEmptyAsync();
        if (await RunPhaseAsync(MorphPhase.Rising))
            Settle();
        return MorphTransitionOutcome.Completed;
    }

    private async Task<bool> AwaitLoadAsync(Task loading)
    {
        try
        {
            await loading.WaitAsync(TimeSpan.FromMilliseconds(Options.LoadTimeout));
            return true;
        }
        catch (TimeoutException)
        {
            LoadError = new TimeoutException(
                $"Load did not finish within the {Options.LoadTimeout}ms LoadTimeout budget.");
            return false;
        }
    }

    private async Task RecoverAsync()
    {
        if (await RunPhaseAsync(MorphPhase.Rising))
            Settle();
    }

    protected async Task HoldAtEmptyAsync()
    {
        if (Options.ReducedMotion || Options.SwapDelay <= 0 || _cts.IsCancellationRequested)
            return;

        try
        {
            await Task.Delay(Options.SwapDelay, _cts.Token);
        }
        catch (OperationCanceledException)
        {
            // disposed during the swap hold — fall through; the next phase short-circuits
        }
    }

    protected void ResetDepth()
    {
        MaxDepth = 0;
    }

    protected void Settle()
    {
        Phase = MorphPhase.Idle;
        StateHasChanged();
    }

    // Disposal cancels any in-flight phase wait / swap-hold / animation await, so a component torn
    // down mid-transition doesn't leave a continuation dangling (holding the instance until the JS
    // await resolves — or forever, on a dropped circuit). Virtual so MorphRouteStage can extend it;
    // the generation kernel still guards superseded (non-disposal) transitions.
    public virtual void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
