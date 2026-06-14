using Microsoft.Extensions.Logging;
using ABox.Client.Ui;

namespace ABox.Client.Maui;

public static class MauiProgram
{
	// The ABox server's base address, compiled in (no config file on device).
	//  - Windows / desktop: localhost reaches the host directly.
	//  - Android emulator: the host loopback is 10.0.2.2, NOT localhost — switch this
	//    to "http://10.0.2.2:5179/" for an emulator run (see CLAUDE.md / the plan).
	//  - Real device over Tailscale: use the host's Tailscale IPv4.
	public const string DefaultHostBaseAddress = "http://localhost:5179/";

	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
			});

		builder.Services.AddMauiBlazorWebView();

		// One registration for the whole shared UI (HTTP + feature clients + Morph); only the
		// base address differs per head. (Reduced-motion detection is a WASM-host startup step;
		// the engine defaults to motion-on inside the BlazorWebView, which is fine.)
		builder.Services.AddAboxClientUi(new Uri(DefaultHostBaseAddress));

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
