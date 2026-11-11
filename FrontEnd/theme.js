// Loaded in <head> of every page, before the page is drawn:
// puts back the theme (light / dark) the user chose in Settings.
// (The language is put back by js/main.js.)
(function () {
  try {
    if (localStorage.getItem("tb-theme") === "dark") {
      document.documentElement.setAttribute("data-theme", "dark");
    }
  } catch (e) { /* storage blocked: keep the light theme */ }
})();
