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
internal sealed class BrowserAccessAuth(HttpClient http, IConfiguration config, IJSRuntime js) : IAccessAuth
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

    public async Task SignInAsync()
    {
        // TODO(auth phase 1): set "AccessLoginUrl" in appsettings.json once the Cloudflare Access
        // app exists — the team login URL that redirects back to the app. Until then this is a
        // no-op (no Access app to log into). See docs/auth-phase1-gating.md → "Wire the redirect".
        var loginUrl = config["AccessLoginUrl"];
        if (string.IsNullOrWhiteSpace(loginUrl))
            return;

        await js.InvokeVoidAsync("location.assign", loginUrl);
    }
}
