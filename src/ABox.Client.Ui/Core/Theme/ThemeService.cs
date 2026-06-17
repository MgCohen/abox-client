using Microsoft.JSInterop;

namespace ABox.Client.Ui.Core.Theme;

/// <summary>The three theme choices. <see cref="System"/> follows the OS via prefers-color-scheme.</summary>
public enum ThemeMode { Light, Dark, System }

/// <summary>
/// Owns the current theme mode for the app: reads/persists the choice and applies the
/// <c>data-theme</c> attribute via <c>theme.js</c>. The pre-paint script in each head sets the
/// initial attribute before the app boots; this re-syncs once running and is the canonical place
/// to change the mode. Components subscribe to <see cref="OnChange"/> (the <c>ApiQuery</c> pattern).
/// </summary>
public sealed class ThemeService(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    public ThemeMode Mode { get; private set; } = ThemeMode.System;

    public event Action? OnChange;

    /// <summary>Read the persisted choice and re-assert it. Call once after first render.</summary>
    public async Task InitAsync()
    {
        var module = await ModuleAsync();
        Mode = Parse(await module.InvokeAsync<string>("getSaved"));
        await module.InvokeVoidAsync("sync");
        OnChange?.Invoke();
    }

    public async Task SetAsync(ThemeMode mode)
    {
        if (mode == Mode) return;
        Mode = mode;
        var module = await ModuleAsync();
        await module.InvokeVoidAsync("set", Name(mode));
        OnChange?.Invoke();
    }

    /// <summary>Cycle Light → Dark → System → Light (for a single toggle control).</summary>
    public Task CycleAsync() => SetAsync(Mode switch
    {
        ThemeMode.Light => ThemeMode.Dark,
        ThemeMode.Dark => ThemeMode.System,
        _ => ThemeMode.Light,
    });

    private static string Name(ThemeMode m) => m switch
    {
        ThemeMode.Light => "light",
        ThemeMode.Dark => "dark",
        _ => "system",
    };

    private static ThemeMode Parse(string? s) => s switch
    {
        "light" => ThemeMode.Light,
        "dark" => ThemeMode.Dark,
        _ => ThemeMode.System,
    };

    private async ValueTask<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/ABox.Client.Ui/js/theme.js");

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
            await _module.DisposeAsync();
    }
}
