// Cloudflare Pages Function — same-origin API proxy (docs/auth-phase1-gating.md).
//
// The app is served at app.duckduckweasel.com; this Function handles app.duckduckweasel.com/api/*
// so the app and its data share ONE origin. That makes the Cloudflare Access cookie first-party, so
// every /api fetch carries it — no CORS, no third-party-cookie blocking.
//
// Access gates the /api/* path with the user email allowlist (public shell: the app root stays
// open). This Function then forwards data calls to ABox.Server, authenticating to the server's own
// Access gate with a service token kept in Pages secrets (ACCESS_CLIENT_ID / ACCESS_CLIENT_SECRET).
export async function onRequest({ request, params, env }) {
  const segs = Array.isArray(params.path) ? params.path : (params.path ? [params.path] : []);
  const rel = segs.join('/');

  // Sign-in bounce. The client's "Sign in" navigates the top-level window here; it's under the
  // Access-gated /api/* path, so reaching the Function means Cloudflare already authenticated the
  // user (cookie now set). Send them back to the app root — a relative, same-origin redirect.
  if (rel === 'auth/login') {
    return Response.redirect(new URL('/', request.url).toString(), 302);
  }

  // Proxy everything else to ABox.Server, adding the service-token headers so it passes the API's
  // Access policy. The /api prefix is dropped: /api/projects -> <origin>/projects.
  const src = new URL(request.url);
  const apiOrigin = env.API_ORIGIN || 'https://api.duckduckweasel.com';
  const target = `${apiOrigin}/${rel}${src.search}`;

  const headers = new Headers(request.headers);
  headers.set('CF-Access-Client-Id', env.ACCESS_CLIENT_ID);
  headers.set('CF-Access-Client-Secret', env.ACCESS_CLIENT_SECRET);
  headers.delete('host'); // let fetch set the target host

  const init = { method: request.method, headers, redirect: 'manual' };
  if (request.method !== 'GET' && request.method !== 'HEAD') init.body = request.body;
  return fetch(target, init);
}
