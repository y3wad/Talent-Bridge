// =========================================================
// TalentBridge — app.js
// The only JavaScript left in the project. Blazor (C#) does all the UI work;
// these few helpers do things only the browser can do (C# calls them with IJSRuntime).
// =========================================================

// Runs right away in <head>, before the page is drawn: puts back the saved theme, so a dark-mode user never sees
// a white flash, and the saved language, so an English page never starts from the right. The server marks the pages
// that have English with data-translated (App.razor); the others stay Arabic.
(function () {
  var html = document.documentElement;
  try {
    if (localStorage.getItem("tb-theme") === "dark") html.setAttribute("data-theme", "dark");
    if (localStorage.getItem("tb-language") === "en" && html.hasAttribute("data-translated")) {
      html.lang = "en";
      html.dir = "ltr";
    }
  } catch (e) { /* storage blocked: keep the light theme and Arabic */ }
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

  // ---- language: saves the choice, and sets the language on the screen and its direction on <html>
  // (they differ on a page that is only in Arabic) ----
  setLanguage: function (chosen, shown) {
    tb.save("tb-language", chosen);
    document.documentElement.lang = shown;
    document.documentElement.dir = shown === "en" ? "ltr" : "rtl";
  },

  // ---- copy text (team invite code) ----
  copy: function (text) {
    if (navigator.clipboard) return navigator.clipboard.writeText(text).catch(function () {});
  }
};

// ---- form messages in the page's language ----
// The browser writes "Please fill out this field" in its own language, so the same checks get our own texts here.
(function () {
  var texts = {
    ar: {
      required: "هذا الحقل مطلوب.", choose: "اختر من القائمة.", tick: "ضع علامة هنا للمتابعة.",
      email: "أدخل بريداً إلكترونياً صحيحاً، مثل name@example.com.", url: "أدخل رابطاً كاملاً يبدأ بـ https://.",
      short: "النص أقصر من المطلوب.", long: "النص أطول من المسموح.", other: "القيمة المدخلة غير صحيحة."
    },
    en: {
      required: "This field is required.", choose: "Choose from the list.", tick: "Tick this box to continue.",
      email: "Enter a valid email address, such as name@example.com.", url: "Enter a full link that starts with https://.",
      short: "The text is too short.", long: "The text is too long.", other: "This value is not valid."
    }
  };

  function message(field) {
    var t = texts[document.documentElement.lang === "en" ? "en" : "ar"], v = field.validity;
    if (v.valueMissing) return field.type === "checkbox" ? t.tick : field.tagName === "SELECT" ? t.choose : t.required;
    if (v.typeMismatch) return field.type === "email" ? t.email : field.type === "url" ? t.url : t.other;
    if (v.tooShort) return t.short;
    if (v.tooLong) return t.long;
    return v.valid ? "" : t.other;
  }

  // a custom text keeps a field invalid until it is cleared: clear before each check and after each change
  function clear(field) { if (field.setCustomValidity) field.setCustomValidity(""); }

  document.addEventListener("invalid", function (e) { clear(e.target); e.target.setCustomValidity(message(e.target)); }, true);
  document.addEventListener("input", function (e) { clear(e.target); }, true);
  document.addEventListener("change", function (e) { clear(e.target); }, true);
  document.addEventListener("click", function (e) {
    var button = e.target.closest && e.target.closest("button, input[type=submit]");
    if (button && button.form && button.type === "submit") Array.prototype.forEach.call(button.form.elements, clear);
  }, true);
})();
