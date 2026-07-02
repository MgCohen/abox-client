namespace ABox.Client.Ui.Core.Auth;

/// <summary>
/// Phase-1 gating seam (see <c>docs/auth-phase1-gating.md</c>). The API lives behind Cloudflare
/// Access; the client can't enforce auth (it's a public WASM bundle), so this only drives the
/// <em>UI</em> — a silent probe to decide whether to show a sign-in affordance, and the redirect
/// that starts the Access login. The real boundary is the Access policy on the API.
/// </summary>
/// <remarks>
/// Head-specific: the web head implements this against the browser (credentialed fetch +
/// full-page redirect). Other heads (MAUI) get <see cref="AlwaysAuthenticated"/>, a no-op that
/// reports "authenticated" so no login UI shows — browser-cookie gating doesn't apply there, and
/// native gating is out of scope for phase 1.
/// </remarks>
public interface IAccessAuth
{
    /// <summary>
    /// Credentialed probe against the gated API. <c>true</c> when a data read succeeds (the Access
    /// session cookie is present and valid); <c>false</c> on a 401/redirect/network failure, which
    /// is how an unauthenticated cross-origin call surfaces. <c>false</c> ⇒ reveal sign-in.
    /// </summary>
    Task<bool> IsAuthenticatedAsync();

    /// <summary>
    /// Begin the full-page redirect to the Cloudflare Access login. Returns <c>true</c> when a
    /// redirect was actually started; <c>false</c> when sign-in isn't wired up yet (no configured
    /// login URL) so the caller can tell the user instead of appearing to do nothing.
    /// </summary>
    Task<bool> SignInAsync();
}

/// <summary>
/// No-op default for heads without browser-cookie gating: always reports authenticated, so the
/// login UI stays hidden. Replaced by the web head's browser implementation.
/// </summary>
public sealed class AlwaysAuthenticated : IAccessAuth
{
    public Task<bool> IsAuthenticatedAsync() => Task.FromResult(true);
    public Task<bool> SignInAsync() => Task.FromResult(true);
}
