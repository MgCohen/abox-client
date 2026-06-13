// Startup intro screen (#splash) controller.
//
// Behaviour: the splash is a "tap to enter" gate. It plays its intro (splash.css) and then
// STAYS up — it does NOT auto-hand-off when Blazor mounts. The app boots behind it; the
// splash only dismisses when the user clicks/taps it. The node is kept in the DOM (just
// hidden) so the debug button can replay it.
//
// Framework-agnostic: no interop, works the same for the WASM (web) and BlazorWebView
// (MAUI) heads.
(function () {
    var splash = document.getElementById('splash');
    if (!splash) {
        return;
    }

    function dismiss() {
        splash.classList.add('splash--done');
    }

    // Click-to-dismiss is TEMPORARILY DISABLED while we tune the intro — accidental clicks
    // were dropping into the app and forcing a reload. Re-enable by uncommenting:
    // splash.addEventListener('click', dismiss);
    void dismiss;

    // Replay: clear the dismissed state and restart the CSS animations by reflowing each
    // animated node (animation: none -> force reflow -> animation: '').
    function replay() {
        splash.classList.remove('splash--done');
        var nodes = splash.querySelectorAll('.splash__board, .splash__text, .splash__dot');
        for (var i = 0; i < nodes.length; i++) {
            var n = nodes[i];
            n.style.animation = 'none';
            void n.offsetWidth;
            n.style.animation = '';
        }
    }

    // Debug restart button — only wired up / shown on local dev hosts so it never ships on a
    // production web deploy. (On MAUI the WebView host is 0.0.0.0, so it currently shows there
    // too; gate it behind a Development build flag before releasing the app.)
    var restart = document.getElementById('splash-restart');
    if (restart) {
        var h = location.hostname;
        var isDev = h === '' || h === 'localhost' || h === '127.0.0.1' || h === '0.0.0.0' || h === '[::1]';
        if (isDev) {
            restart.hidden = false;
            restart.addEventListener('click', function (e) {
                e.stopPropagation();
                replay();
            });
        }
    }
})();
