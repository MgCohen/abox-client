using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace ABox.Client.Web;

/// <summary>
/// Tunes the browser <c>fetch</c> for the Access-gated same-origin API (docs/auth-phase1-gating.md):
/// <list type="bullet">
/// <item><b>redirect: manual</b> — the whole host is behind Cloudflare Access, so a read normally
/// returns data directly. But if the Access session EXPIRES mid-use, the next call gets a <c>302</c>
/// to the login — a *same-origin* redirect the browser would otherwise <b>follow</b> into the
/// cross-origin login page, where the request stalls and never resolves (the UI would hang on its
/// loading state). With <c>manual</c> the <c>302</c> surfaces immediately as an opaque-redirect
/// failure, so the page shows its error panel instead; a reload re-runs the Access login.</item>
/// <item><b>credentials: include</b> — harmless same-origin (cookies flow anyway) and keeps an
/// absolute/dev base working.</item>
/// </list>
/// Web/WASM only: these are browser concepts; the MAUI native client manages its own transport.
/// </summary>
internal sealed class BrowserCredentialsHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        request.SetBrowserRequestOption("redirect", "manual");
        return base.SendAsync(request, cancellationToken);
    }
}
