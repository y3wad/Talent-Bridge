// =========================================================
// TalentBridge — app.js
// The only JavaScript left in the project. Blazor (C#) does all the UI work;
// these few helpers do things only the browser can do (C# calls them with IJSRuntime).
// =========================================================

// Runs right away in <head>, before the page is drawn: puts back the saved theme
// so a dark-mode user never sees a white flash.
(function () {
  try {
    if (localStorage.getItem("tb-theme") === "dark") {
      document.documentElement.setAttribute("data-theme", "dark");
    }
  } catch (e) { /* storage blocked: keep the light theme */ }
})();

window.tb = {
  // ---- saved choices (localStorage) ----
  load: function (key) {
    try { return localStorage.getItem(key); } catch (e) { return null; }
  },
  save: function (key, value) {
    try { localStorage.setItem(key, value); } catch (e) { /* storage blocked */ }
  },

  // ---- dark mode: data-theme="dark" on <html> ----
  setTheme: function (theme) {
    if (theme === "dark") document.documentElement.setAttribute("data-theme", "dark");
    else document.documentElement.removeAttribute("data-theme");
    tb.save("tb-theme", theme);
  },

  // ---- language direction on <html> (Arabic = rtl, English = ltr) ----
  setLanguage: function (lang) {
    document.documentElement.lang = lang;
    document.documentElement.dir = lang === "en" ? "ltr" : "rtl";
  },

  // ---- copy text (team invite code) ----
  copy: function (text) {
    if (navigator.clipboard) return navigator.clipboard.writeText(text).catch(function () {});
  }
};
