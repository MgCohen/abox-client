using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;
using ABox.Client.Ui.Core.Auth;

namespace ABox.Client.Web;

/// <summary>
/// Web-head <see cref="IAccessAuth"/> over Cloudflare Access, same-origin edition. The app and the
/// API share one origin (a Pages Function proxies <c>/api/*</c> to ABox.Server), so the Access
/// cookie is first-party. The probe is a same-origin read of the gated API: success ⇒ the Access
/// session is valid; any failure (the unauthenticated call is 302'd to the cross-origin login, which
/// the browser won't expose to <c>fetch</c>) ⇒ unauthenticated, so the UI offers sign-in. This only
/// drives UI — the real gate is the Access policy on <c>/api/*</c>. See
/// <c>docs/auth-phase1-gating.md</c>.
/// </summary>
internal sealed class BrowserAccessAuth(HttpClient http, IConfiguration config, IJSRuntime js) : IAccessAuth
{
    // The canonical gated read used as the auth probe. Relative to the /api/ base ⇒ /api/projects.
    private const string ProbePath = "projects";

    // Same-origin path the Sign in button navigates to; overridable via config.
    private const string DefaultSignInPath = "/api/auth/login";

    public async Task<bool> IsAuthenticatedAsync()
    {
        try
        {
            using var response = await http.GetAsync(ProbePath);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            // Unauthenticated calls are 302'd to the cross-origin Access login, which the browser
            // won't expose to fetch — surfaces as a network/opaque-redirect failure.
            return false;
        }
        catch (OperationCanceledException)
        {
            // Probe timed out / was cancelled — can't confirm a session. Treat as not-signed-in
            // (offer sign-in) rather than letting it throw out of the caller's render path.
            return false;
        }
    }

    public async Task<bool> SignInAsync()
    {
        // Same-origin sign-in: navigate the top-level window to a path under the Access-gated
        // /api/* space. Cloudflare intercepts it with the login (the app shell itself is public),
        // and once authenticated the Pages Function 302s the browser back to the app root — a
        // relative, same-origin redirect Access allows. The cookie is first-party, so the app's
        // subsequent /api reads carry it. No team login URL / audience tag needed.
        var signInPath = config["AccessSignInPath"] ?? DefaultSignInPath;
        await js.InvokeVoidAsync("location.assign", signInPath);
        return true;
    }
}
