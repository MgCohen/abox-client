using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace ABox.Client.Web;

/// <summary>
/// Sends every API request as a credentialed cross-origin call so the Cloudflare Access cookie
/// (<c>CF_Authorization</c>, set on <c>api.duckduckweasel.com</c>) rides along. The app
/// (<c>abox-app.pages.dev</c>) and the API are different origins, so the browser drops cookies
/// from <c>fetch</c> by default — without this, an authenticated user still gets blocked once
/// Access is enabled. Web/WASM only: the extension is a browser concept; the MAUI native client
/// manages its own cookies. See <c>docs/auth-phase1-gating.md</c>.
/// </summary>
internal sealed class BrowserCredentialsHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        return base.SendAsync(request, cancellationToken);
    }
}
