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

// Prod topology (docs/auth-phase1-gating.md): the app and API share ONE origin — a Cloudflare
// Pages Function proxies "<app origin>/api/*" to ABox.Server — so the Access cookie is first-party.
// HostBaseAddress is therefore a RELATIVE path ("api/") resolved against this app's own origin.
// A dev can still set an ABSOLUTE HostBaseAddress (e.g. http://localhost:5179/) to hit a server
// directly, and the localStorage override below still wins for trusted hosts.
var configBase = builder.Configuration["HostBaseAddress"];

// Resolved lazily: the localStorage override (read post-build, below) lands before the
// HttpClient is first constructed, so the provider sees the final value.
var resolvedBase =
    string.IsNullOrWhiteSpace(configBase) ? new Uri(builder.HostEnvironment.BaseAddress)
    : Uri.TryCreate(configBase, UriKind.Absolute, out var absoluteBase) ? absoluteBase
    : new Uri(new Uri(builder.HostEnvironment.BaseAddress), configBase);

// Gating (docs/auth-phase1-gating.md): the API is same-origin behind Cloudflare Access, so the
// first-party cookie flows automatically; BrowserAccessAuth drives the sign-in affordance and the
// probe. Registered before AddAboxClientUi so it wins over the shared no-op default.
builder.Services.AddScoped<IAccessAuth, BrowserAccessAuth>();
builder.Services.AddAboxClientUi(
    () => resolvedBase,
    () => new BrowserCredentialsHandler { InnerHandler = new HttpClientHandler() });

var host = builder.Build();

// Optional runtime override of the backend address, for pointing at a temporary tunnel
// without re-publishing the client: set localStorage["aboxApiBase"] in devtools, reload.
// localStorage ONLY by design — a URL/query-param override would let a crafted link repoint
// this trusted client at a hostile backend. Falls back to the baked appsettings.json value.
//
// And only honored if it points at a TRUSTED host (the named tunnel domain, temp Cloudflare
// tunnels, or localhost). Because every API call is credentialed (BrowserCredentialsHandler),
// a tampered localStorage value must not be able to repoint this client at an arbitrary backend
// and send credentials there — so an off-allowlist override is ignored and the baked value stands.
var js = (IJSInProcessRuntime)host.Services.GetRequiredService<IJSRuntime>();
var overrideBase = js.Invoke<string?>("localStorage.getItem", "aboxApiBase");
if (!string.IsNullOrWhiteSpace(overrideBase)
    && Uri.TryCreate(overrideBase, UriKind.Absolute, out var parsed)
    && IsTrustedApiBase(parsed))
{
    resolvedBase = parsed;
}

// Allowlist for the override above: known API hosts only. https required, except http on localhost.
static bool IsTrustedApiBase(Uri uri)
{
    var host = uri.Host;
    var hostAllowed =
        host is "localhost" or "127.0.0.1"
        || host.Equals("duckduckweasel.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".duckduckweasel.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".trycloudflare.com", StringComparison.OrdinalIgnoreCase);

    var schemeAllowed =
        uri.Scheme == Uri.UriSchemeHttps
        || (uri.Scheme == Uri.UriSchemeHttp && host is "localhost" or "127.0.0.1");

    return hostAllowed && schemeAllowed;
}

await host.Services.DetectReducedMotionAsync();
await host.RunAsync();
