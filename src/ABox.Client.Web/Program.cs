using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using ABox.Morph;
using ABox.Client.Ui;
using ABox.Client.Ui.Core.Auth;
using ABox.Client.Web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// In dev the WASM DevServer is a different origin than the ABox server, so HostBaseAddress
// (from appsettings.json) points at the Host. If the Host ever serves this bundle itself,
// drop the override and same-origin BaseAddress takes over.
var configBase = builder.Configuration["HostBaseAddress"]
                 ?? builder.HostEnvironment.BaseAddress;

// Resolved lazily: the localStorage override (read post-build, below) lands before the
// HttpClient is first constructed, so the provider sees the final value.
var resolvedBase = new Uri(configBase);

// Gating (docs/auth-phase1-gating.md): send API calls as credentialed cross-origin requests so
// the Cloudflare Access cookie flows, and probe/redirect for login via the browser. Registered
// before AddAboxClientUi so it wins over the shared no-op default.
builder.Services.AddScoped<IAccessAuth, BrowserAccessAuth>();
builder.Services.AddAboxClientUi(
    () => resolvedBase,
    () => new BrowserCredentialsHandler { InnerHandler = new HttpClientHandler() });

var host = builder.Build();

// Optional runtime override of the backend address, for pointing at a temporary tunnel
// without re-publishing the client: set localStorage["aboxApiBase"] in devtools, reload.
// localStorage ONLY by design — a URL/query-param override would let a crafted link repoint
// this trusted client at a hostile backend. Falls back to the baked appsettings.json value.
var js = (IJSInProcessRuntime)host.Services.GetRequiredService<IJSRuntime>();
var overrideBase = js.Invoke<string?>("localStorage.getItem", "aboxApiBase");
if (!string.IsNullOrWhiteSpace(overrideBase) && Uri.TryCreate(overrideBase, UriKind.Absolute, out var parsed))
    resolvedBase = parsed;

await host.Services.DetectReducedMotionAsync();
await host.RunAsync();
