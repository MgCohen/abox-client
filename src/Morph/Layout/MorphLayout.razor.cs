using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Morph;

// The layout-transition orchestrator. C# owns the dance; JS is a dumb measure + play
// primitive (MorphInterop.MeasureRects/PlayFlip); appearance is 100% CSS (the per-item
// .morph-item-enter/-exit rules). Reuses the shipped completion/generation kernel
// (PhaseCompletion + WaitForAnimationsAsync) rather than duplicating it — it composes the
// kernel, it does not inherit MorphStageBase (whose depth/load/error semantics don't apply).
public partial class MorphLayout<TItem, TKey>
{
    [Inject] private MorphOptions Options { get; set; } = default!;
    [Inject] private MorphInterop Interop { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = default!;

    [Parameter, EditorRequired] public Func<TItem, TKey> ItemKey { get; set; } = default!;

    [Parameter, EditorRequired] public RenderFragment<TItem> ChildContent { get; set; } = default!;

    // Applied to the container alongside .morph-layout so the caller owns the track (grid/flex).
    [Parameter] public string? Class { get; set; }

    private ElementReference _stage;
    private readonly List<Entry> _rendered = [];
    private readonly PhaseCompletion _completion = new();
    private Dictionary<string, Rect>? _first;
    private bool _initialized;

    // Move = a survivor relocating via FLIP (no appearance change, rides on top); Enter/Leave
    // carry the per-item appearance class; Idle is the settled rest state.
    private enum ItemPhase { Idle, Move, Enter, Leave }

    private sealed record Entry(string Key, TItem Item, ItemPhase Phase, string? Pin);

    private string KeyOf(TItem item) =>
        ItemKey(item)?.ToString()
        ?? throw new InvalidOperationException("MorphLayout.ItemKey returned null; every item needs a stable, non-null key.");

    protected override async Task OnParametersSetAsync()
    {
        if (!_initialized)
        {
            _initialized = true;
            Reset(Items);                 // initial mount just renders — no transition
            return;
        }

        var desired = Items.ToList();
        var desiredKeys = desired.Select(KeyOf).ToList();
        var live = _rendered.Where(e => e.Phase != ItemPhase.Leave).Select(e => e.Key).ToList();

        // No membership/order change, or reduced motion: render the new set, no transition.
        if (desiredKeys.SequenceEqual(live) || Options.ReducedMotion)
        {
            Reset(desired);
            return;
        }

        // FIRST — transform-inclusive rects of everything currently shown. The DOM still holds
        // the OLD layout (we haven't mutated _rendered yet); an interrupt re-measures from where
        // things visually are, so a redirected transition glides instead of jumping.
        _first = await Interop.MeasureRectsAsync(_stage);

        var liveSet = new HashSet<string>(live);
        var desiredSet = new HashSet<string>(desiredKeys);

        var next = new List<Entry>(desired.Count + 4);
        foreach (var item in desired)
        {
            var key = KeyOf(item);
            next.Add(new Entry(key, item, liveSet.Contains(key) ? ItemPhase.Move : ItemPhase.Enter, null));
        }
        // Leavers stay mounted, pinned out of flow at their FIRST box, so survivors can FLIP
        // into the freed cell while the leaver melts in place.
        foreach (var e in _rendered.Where(e => e.Phase != ItemPhase.Leave))
        {
            if (!desiredSet.Contains(e.Key))
                next.Add(e with { Phase = ItemPhase.Leave, Pin = PinStyle(e.Key) });
        }

        _rendered.Clear();
        _rendered.AddRange(next);
        _completion.Begin();              // bump generation — supersedes any in-flight transition
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Scheduled once per generation; only when a transition is pending (_first captured).
        if (_first is null || !_completion.TryBeginWait(out var generation))
            return;

        try
        {
            // PLAY — survivors invert+play to their LAST box; enterers/leavers are skipped (the
            // former have no FIRST, the latter are pinned at FIRST so they don't move).
            await Interop.PlayFlipAsync(_stage, _first, Options.LayoutMs, Options.LayoutEase);
            // One await covers both the FLIP transforms and the CSS enter/exit keyframes.
            await Interop.WaitForAnimationsAsync(_stage);
        }
        catch (JSException)
        {
            // AbortError: a newer transition cancelled the in-flight animations; the generation
            // check below discards this superseded run.
        }

        if (!_completion.IsCurrent(generation))
            return;

        // Settle — drop the leavers, clear phases (z-index/pin fall away), end the generation.
        _rendered.RemoveAll(e => e.Phase == ItemPhase.Leave);
        for (var i = 0; i < _rendered.Count; i++)
            _rendered[i] = _rendered[i] with { Phase = ItemPhase.Idle, Pin = null };
        _first = null;
        _completion.Clear();
        StateHasChanged();
    }

    private void Reset(IEnumerable<TItem> items)
    {
        _rendered.Clear();
        foreach (var item in items)
            _rendered.Add(new Entry(KeyOf(item), item, ItemPhase.Idle, null));
        _first = null;
    }

    private string? PinStyle(string key) =>
        _first is not null && _first.TryGetValue(key, out var r)
            ? string.Create(CultureInfo.InvariantCulture,
                $"position:absolute;left:{r.Left}px;top:{r.Top}px;width:{r.Width}px;height:{r.Height}px;margin:0")
            : null;

    private static string PhaseClass(ItemPhase phase) => phase switch
    {
        ItemPhase.Enter => "morph-item-enter",
        ItemPhase.Leave => "morph-item-exit",
        _ => string.Empty,            // Move only translates (FLIP); Idle is at rest
    };

    // Z-order: move > enter > leave > idle, so movers glide over melting leavers and incomers
    // cover them. Survivors are over-tiered as movers for the whole transition (a non-moving one
    // sitting at z:3 is harmless); Blazor owns z-index end to end, so it clears at settle.
    private static string HostStyle(Entry entry) => entry.Phase switch
    {
        ItemPhase.Move => "z-index:3",
        ItemPhase.Enter => "z-index:2",
        ItemPhase.Leave => $"z-index:1;{entry.Pin}",
        _ => string.Empty,
    };
}
