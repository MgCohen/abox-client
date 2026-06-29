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

    private async ValueTask<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/ABox.Morph/morph.js");

    public async ValueTask DisposeAsync()
    {
        if (_module is null)
            return;

        try
        {
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // The Blazor Server/Hybrid circuit was already torn down — the JS module went
            // with it, so there is nothing left to dispose. (Never thrown on standalone WASM.)
        }
    }
}
