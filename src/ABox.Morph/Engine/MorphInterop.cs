using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace ABox.Morph;

public sealed class MorphInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async Task<bool> PrefersReducedMotionAsync()
    {
        var module = await ModuleAsync();
        return await module.InvokeAsync<bool>("prefersReducedMotion");
    }

    public async Task WaitForAnimationsAsync(ElementReference stage)
    {
        var module = await ModuleAsync();
        await module.InvokeVoidAsync("waitForAnimations", stage);
    }

    // FIRST/LAST for a layout transition: the transform-inclusive, container-relative rect
    // of every [data-morph-key] currently in the DOM, keyed by that attribute.
    public async Task<Dictionary<string, Rect>> MeasureRectsAsync(ElementReference container)
    {
        var module = await ModuleAsync();
        return await module.InvokeAsync<Dictionary<string, Rect>>("measureRects", container);
    }

    // INVERT/PLAY: for each survivor (a key present in first), measure LAST, cancel any
    // in-flight FLIP, and animate the box change back to zero. Enterers/leavers are skipped.
    public async Task PlayFlipAsync(ElementReference container, IReadOnlyDictionary<string, Rect> first, int durMs, string ease)
    {
        var module = await ModuleAsync();
        await module.InvokeVoidAsync("playFlip", container, first, durMs, ease);
    }

    // Wire the MorphKnob's pointer-drag + key handling in JS (the only thing C#/CSS can't do),
    // routing intent back to the component's [JSInvokable] callbacks. Returns the JS handle whose
    // dispose() detaches the listeners on teardown. Generic so the engine stays uncoupled from the
    // component type.
    public async Task<IJSObjectReference> InitKnobAsync<T>(ElementReference knob, DotNetObjectReference<T> target)
        where T : class
    {
        var module = await ModuleAsync();
        return await module.InvokeAsync<IJSObjectReference>("initKnob", knob, target);
    }

    private async ValueTask<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/ABox.Morph/morph.js");

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
            await _module.DisposeAsync();
    }
}
