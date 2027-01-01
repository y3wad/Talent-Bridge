// =========================================================
// TalentBridge — service-worker.js (D138)
// The browser runs this file beside the pages, in the installed app and in a normal tab. It does one thing: when a page
// cannot be opened because there is no connection, it answers with "You are offline" and a button to try again.
//
// It stores nothing: no page, no file, no personal data and nothing of the sign-in. So it can never show an old page or an
// old file after an update. The offline page is the text in this file, and everything else comes from the server as before.
// =========================================================

self.addEventListener("install", function (e) {
  // nothing is stored that could be from another version, so a new version of this file takes over at once
  self.skipWaiting();
  // What a page sends goes past this file, where the browser can do that: a tab that closes tells the server so (D109), and
  // some browsers lose that message when a worker stands in between
  if (e.addRoutes) e.waitUntil(e.addRoutes({ condition: { requestMethod: "POST" }, source: "network" }).catch(function () {}));
});

self.addEventListener("activate", function (e) { e.waitUntil(self.clients.claim()); });

self.addEventListener("fetch", function (e) {
  // only the opening of a page. Files, the live connection and whatever a page sends are left to the browser
  if (e.request.mode !== "navigate" || e.request.method !== "GET") return;
  e.respondWith(fetch(e.request).catch(offline)); // an answer of any kind is passed on, also an error or a sign-in page
});

// 503: whoever asked can see that this is not the page
function offline() {
  var nonce = crypto.randomUUID();
  return new Response(page.replace("{nonce}", nonce), {
    status: 503,
    headers: {
      "Content-Type": "text/html; charset=utf-8",
      "Cache-Control": "no-store",
      "Content-Security-Policy": "default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-" + nonce + "'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'"
    }
  });
}

// The page has everything in it, because nothing can be loaded: the logo (assets/logo.svg), the colours of css/common.css and
// both languages. Its script puts back the saved language and theme, as js/app.js does. The button is a link to the same address.
var page = `<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <meta name="theme-color" content="#f6f8fd">
  <title>TalentBridge</title>
  <style>
    html { --bg: #f6f8fd; --title: #0f1f4b; --text: #5b6885; }
    html[data-theme="dark"] { color-scheme: dark; --bg: #0b1222; --title: #e8edfb; --text: #a3aec8; }
    html[lang="ar"] [lang="en"], html[lang="en"] [lang="ar"] { display: none; }
    body {
      min-height: 100vh; min-height: 100dvh; box-sizing: border-box; margin: 0; padding: 24px;
      display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 14px;
      background: var(--bg); color: var(--text); font: 16px/1.7 "IBM Plex Sans Arabic", system-ui, sans-serif; text-align: center;
    }
    svg { width: 72px; height: 72px; }
    h1 { margin: 0; color: var(--title); font-size: 26px; line-height: 1.4; }
    p { margin: 0; max-width: 420px; }
    a { margin-top: 10px; padding: 11px 26px; border-radius: 12px; background: #2f6bff; color: #fff; font-weight: 600; text-decoration: none; }
    a:hover { background: #1d4fd8; }
    a:focus-visible { outline: 3px solid rgba(47, 107, 255, .45); outline-offset: 3px; }
  </style>
  <script nonce="{nonce}">
    try {
      var html = document.documentElement;
      if (localStorage.getItem("tb-language") === "en") { html.lang = "en"; html.dir = "ltr"; }
      if (localStorage.getItem("tb-theme") === "dark") {
        html.setAttribute("data-theme", "dark");
        document.querySelector("meta[name=theme-color]").content = "#0b1222";
      }
    } catch (e) { /* storage blocked: Arabic and the light theme */ }
  </script>
</head>
<body>
  <svg viewBox="0 0 40 40" aria-hidden="true">
    <rect x="13" y="1" width="16" height="23" rx="8" fill="#2f6bff" transform="rotate(40 21 12.5)"/>
    <rect x="11" y="16" width="16" height="23" rx="8" fill="#34c6a5" fill-opacity=".92" transform="rotate(40 19 27.5)"/>
    <circle cx="20" cy="20" r="4.2" fill="#0f1f4b"/>
  </svg>
  <h1><span lang="ar">أنت غير متصل بالإنترنت</span><span lang="en">You are offline</span></h1>
  <p lang="ar">تعذّر فتح الصفحة. تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى.</p>
  <p lang="en">The page could not be opened. Check your internet connection, then try again.</p>
  <a href=""><span lang="ar">حاول مرة أخرى</span><span lang="en">Try again</span></a>
</body>
</html>`;
