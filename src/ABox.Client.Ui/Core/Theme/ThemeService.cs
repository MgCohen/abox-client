using Microsoft.JSInterop;

namespace ABox.Client.Ui.Core.Theme;

/// <summary>The three theme choices. <see cref="System"/> follows the OS via prefers-color-scheme.</summary>
public enum ThemeMode { Light, Dark, System }

/// <summary>
/// Owns the current theme mode for the app. The pre-paint script in each head (index.html) is the
/// single source of the effective-theme rule: it applies the initial <c>data-theme</c> before paint,
/// tracks OS changes, and exposes a global <c>aboxTheme(mode)</c> that persists + re-applies. This
/// service is the typed C# entry point over it — it reads the saved choice (built-in
/// <c>localStorage.getItem</c>) and changes the mode via that one global. Components subscribe to
/// <see cref="OnChange"/> (the <c>ApiQuery</c> pattern).
/// </summary>
public sealed class ThemeService(IJSRuntime js)
{
    private const string Key = "abox-theme";

    public ThemeMode Mode { get; private set; } = ThemeMode.System;

    public event Action? OnChange;

    /// <summary>Sync <see cref="Mode"/> from the persisted choice. Call once after first render.
    /// The visual is already correct (the pre-paint script applied it), so this only updates state.</summary>
    public async Task InitAsync()
    {
        Mode = Parse(await js.InvokeAsync<string?>("localStorage.getItem", Key));
        OnChange?.Invoke();
    }

    public async Task SetAsync(ThemeMode mode)
    {
        if (mode == Mode) return;
        Mode = mode;
        await js.InvokeVoidAsync("aboxTheme", Name(mode));   // persists + re-applies (one source of truth)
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
}
