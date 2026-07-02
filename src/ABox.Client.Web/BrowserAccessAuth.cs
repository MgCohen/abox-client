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
        // "AccessLoginUrl" is the Cloudflare Access team login endpoint (no query string). Empty ⇒
        // sign-in isn't wired: return false so the UI can say so rather than leaving the button
        // silently dead. See docs/auth-phase1-gating.md → Part B step 3.
        var loginUrl = config["AccessLoginUrl"];
        if (string.IsNullOrWhiteSpace(loginUrl))
            return false;

        // Return to whichever origin the user signed in from — prod, a branch preview, or localhost
        // — instead of hard-pinning one deployment. BaseUri is the app's own host (not attacker-
        // controllable in any way that matters), and Access still only honors redirect targets it's
        // configured to allow, so an off-list origin is refused by Cloudflare, not by us.
        var separator = loginUrl.Contains('?') ? '&' : '?';
        var target = $"{loginUrl}{separator}redirect_url={Uri.EscapeDataString(nav.BaseUri)}";

        await js.InvokeVoidAsync("location.assign", target);
        return true;
    }
}
