using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;
using ABox.Client.Ui.Core.Auth;

namespace ABox.Client.Web;

/// <summary>
/// Web-head <see cref="IAccessAuth"/> over Cloudflare Access. The probe is a credentialed read of
/// the gated API: success ⇒ the Access session is valid; any failure (401, a redirect to the login
/// the browser can't follow cross-origin, or a network error) ⇒ unauthenticated, so the UI offers
/// sign-in. This only drives UI — the real gate is the Access policy on the API. See
/// <c>docs/auth-phase1-gating.md</c>.
/// </summary>
internal sealed class BrowserAccessAuth(HttpClient http, IConfiguration config, IJSRuntime js, NavigationManager nav) : IAccessAuth
{
    // The canonical gated read used as the auth probe. Returns 200 with data when authenticated.
    private const string ProbePath = "projects";

    public async Task<bool> IsAuthenticatedAsync()
    {
        try
        {
            using var response = await http.GetAsync(ProbePath);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            // Unauthenticated cross-origin calls surface as a network/CORS failure (Access answers
            // with a redirect to its login, which the browser won't expose to fetch).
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
        // "AccessLoginUrl" is the Cloudflare Access team login endpoint (no query string); "AccessAud"
        // is the gated app's Audience tag (the `kid` Access needs to resolve the application). Either
        // missing ⇒ sign-in isn't wired: return false so the UI can say so rather than leaving the
        // button silently dead. See docs/auth-phase1-gating.md → Part B.
        var loginUrl = config["AccessLoginUrl"];
        var aud = config["AccessAud"];
        if (string.IsNullOrWhiteSpace(loginUrl) || string.IsNullOrWhiteSpace(aud))
            return false;

        // Cloudflare Access only honors a *relative path on the gated API origin* as its post-login
        // redirect_url — an absolute or cross-origin value is rejected (400), so we can't return to
        // this SPA directly. Instead we bounce through a generic server endpoint on the API,
        // "AccessReturnPath" (e.g. /auth/return?to=<client origin>): once the Access cookie is set,
        // that endpoint validates the origin against its allowlist and 302s the browser back here.
        // BaseUri is this deployment's own origin, so prod / a branch preview / localhost each return
        // to themselves (provided the server allowlists them). See docs/auth-phase1-gating.md.
        var returnPath = config["AccessReturnPath"] ?? "/auth/return";
        var returnTo = $"{returnPath}?to={Uri.EscapeDataString(nav.BaseUri)}";
        var target = $"{loginUrl}?kid={Uri.EscapeDataString(aud)}&redirect_url={Uri.EscapeDataString(returnTo)}";

        await js.InvokeVoidAsync("location.assign", target);
        return true;
    }
}
