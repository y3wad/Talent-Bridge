// =========================================================
// TalentBridge — app.js
// The only JavaScript in the pages (service-worker.js runs beside them). Blazor (C#) does all the UI work;
// these few helpers do things only the browser can do (C# calls them with IJSRuntime).
// =========================================================

// The theme: data-theme="dark" on <html>, and the colour of the bar at the top of a phone and of the installed app (D138),
// which is that of our header (--surface in css/common.css).
function showTheme(dark) {
  var html = document.documentElement, bar = document.querySelector('meta[name="theme-color"]');
  if (dark) html.setAttribute("data-theme", "dark");
  else html.removeAttribute("data-theme");
  if (bar) bar.content = dark ? "#121b30" : "#ffffff";
}

// Runs right away in <head>, before the page is drawn: puts back the saved theme, so a dark-mode user never sees
// a white flash, and the saved language, so an English page never starts from the right. The server marks the pages
// that have English with data-translated (App.razor); the others stay Arabic.
(function () {
  var html = document.documentElement;
  try {
    if (localStorage.getItem("tb-theme") === "dark") showTheme(true);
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

  // ---- dark mode, from the settings ----
  setTheme: function (theme) {
    showTheme(theme === "dark");
    tb.save("tb-theme", theme);
  },

  // ---- a picture that the server sends over the page's own connection (an ID): it gets no address that can be opened
  // again, and the browser does not store it. Answers false when the browser cannot show it. ----
  showPicture: async function (image, stream, type) {
    var address = URL.createObjectURL(new Blob([await stream.arrayBuffer()], { type: type }));
    image.src = address;
    try { await image.decode(); return true; }
    catch (e) { return false; }
    finally { URL.revokeObjectURL(address); }
  },

  // ---- language: saves the choice, and sets the language on the screen and its direction on <html>
  // (they differ on a page that is only in Arabic) ----
  setLanguage: function (chosen, shown) {
    tb.save("tb-language", chosen);
    document.documentElement.lang = shown;
    document.documentElement.dir = shown === "en" ? "ltr" : "rtl";
  },

  // ---- the time zone of the browser, such as "Asia/Amman" (Services/VisitorClock.cs) ----
  timeZone: function () {
    try { return Intl.DateTimeFormat().resolvedOptions().timeZone || null; } catch (e) { return null; }
  },

  // ---- another tab signed in with "Remember me" or renewed that session: the page checks whether it is still this
  // tab's account (Components/Shared/SessionGate.razor). And a page that closes tells the server, with the key it got from there:
  // without "Remember me" the sign-in then ends a minute later, unless the page was only loaded again (Auth/ClosedTabs.cs). A
  // tab that sleeps or loses its connection says nothing, so it stays signed in ----
  watchSession: function (page, key) {
    window.addEventListener("storage", function (e) {
      // without a connection the page finds out at its next renewal
      if (e.key === "tb-session" && e.newValue) page.invokeMethodAsync("OnRememberedChanged").catch(function () {});
    });
    window.addEventListener("pagehide", function () { navigator.sendBeacon("tab-closed", key); });
    // "Back" from another site can show the page as it was, but its connection has ended
    window.addEventListener("pageshow", function (e) { if (e.persisted) location.reload(); });
  },

  // ---- copy text (the recovery codes). False: the browser did not let us ----
  copy: function (text) {
    if (!navigator.clipboard) return false;
    return navigator.clipboard.writeText(text).then(function () { return true; }, function () { return false; });
  },

  // ---- after a move to another page: the focus goes to its title (Components/Shared/FocusTitle.razor), unless the
  // visitor is already inside the page ----
  focusTitle: function () {
    var title = document.querySelector("h1");
    if (!title || (title.closest("main") || title).contains(document.activeElement)) return;
    if (!title.hasAttribute("tabindex")) title.tabIndex = -1;
    title.focus();
  },

  // ---- forms: the cursor goes to the first field with a problem, or to the one with this id, with its label and
  // message in sight. A problem with a whole list, such as too few objectives, has only a message ----
  focusProblem: function (id) {
    var field = id ? document.getElementById(id) : document.querySelector('main [aria-invalid="true"], main .field-problem');
    if (field && field.matches(".field-problem")) field = (field.closest(".field") || field).querySelector("input, select, textarea");
    if (!field) return;
    field.focus({ preventScroll: true }); // the browser would leave a field that is under the header there
    (field.closest(".field") || field).scrollIntoView({ block: "nearest" });
  },

  // ---- forms: a result took the form's place: from the top of the page, with the focus on its title ----
  showResult: function (title) {
    title.focus({ preventScroll: true });
    window.scrollTo({ top: 0, behavior: "instant" });
  },

  // ---- a conversation (Components/Shared/SupportChat.razor). It stays at its end while the visitor is there; further up, a
  // button tells about new messages. Enter sends, and Shift+Enter makes a new line, as Enter does on a touch screen. The text
  // leaves the field at once, so the next one can be typed meanwhile; giveBack returns it when it was not sent ----
  openChat: function (log, more, form, page) {
    var field = form.querySelector("textarea"), atEnd = true;
    function toEnd() { log.scrollTop = log.scrollHeight; more.hidden = true; }
    function send() {
      var text = field.value;
      if (!text.trim()) return;
      field.value = "";
      page.invokeMethodAsync("SendAsync", text).catch(function () { tb.giveBack(field, text); });
    }
    log.addEventListener("scroll", function () {
      atEnd = log.scrollHeight - log.scrollTop - log.clientHeight < 40;
      if (atEnd) more.hidden = true;
    }, { passive: true });
    new MutationObserver(function () {
      if (atEnd || log.querySelector("li:last-child.mine")) toEnd(); else more.hidden = false;
    }).observe(log, { childList: true, subtree: true });
    new ResizeObserver(function () { if (atEnd) toEnd(); }).observe(log);
    more.addEventListener("click", toEnd);
    form.addEventListener("submit", function (e) { e.preventDefault(); send(); field.focus(); });
    field.addEventListener("keydown", function (e) {
      if (e.key !== "Enter" || e.shiftKey || e.isComposing || matchMedia("(pointer: coarse)").matches) return;
      e.preventDefault();
      send();
    });
    toEnd();
  },
  giveBack: function (field, text) { field.value = field.value ? text + "\n" + field.value : text; },

  // ---- a link to a part of a page that comes only after the page has read its data: the browser found nothing to go to ----
  showPart: function (part) {
    if (location.hash === "#" + part.id) part.scrollIntoView();
  },

  // ---- lists: the line marked with the arrow keys stays in sight ----
  show: function (id) {
    var line = document.getElementById(id);
    if (line) line.scrollIntoView({ block: "nearest" });
  }
};

// ---- the installable app (D138) ----
// service-worker.js shows a page of our own when there is no connection, and stores nothing. updateViaCache: the browser asks
// this server for that file every time, so a change in it arrives with the next page. Without it the site works all the same.
window.addEventListener("load", function () {
  if (navigator.serviceWorker) navigator.serviceWorker.register("service-worker.js", { updateViaCache: "none" }).catch(function () {});
});

// ---- a field with an open list (Components/Shared/SearchField.razor) ----
// Enter picks the marked line and the arrows move it; without this Enter would also send the form
document.addEventListener("keydown", function (e) {
  if ((e.key === "Enter" || e.key === "ArrowDown" || e.key === "ArrowUp") && e.target.matches &&
      e.target.matches('[role="combobox"][aria-expanded="true"]')) e.preventDefault();
});

// ---- a search field of a list, and then a click on a link ----
// Leaving the field starts the search. Its answer came after the move to the link's page and led back to the list, so the
// link needed a second click. The search now waits until it is clear that the link was not followed.
(function () {
  var link = null, held = null; // the link that is pressed, and the field whose search waits

  function release() {
    var field = held;
    link = held = null;
    if (field && field.isConnected) field.dispatchEvent(new Event("change", { bubbles: true }));
  }

  document.addEventListener("mousedown", function (e) {
    link = e.button === 0 && e.target.closest ? e.target.closest("a[href]") : null;
    // another filter of the same list keeps the search, and a new window leaves this page as it is
    if (link && (link.pathname === location.pathname || link.target && link.target !== "_self")) link = null;
  }, true);
  document.addEventListener("change", function (e) {
    if (!link || !e.target.matches('main input[type="search"]')) return;
    e.stopImmediatePropagation();
    held = e.target;
  }, true);
  document.addEventListener("click", function (e) {
    if (held && link.contains(e.target) && !(e.ctrlKey || e.metaKey || e.shiftKey || e.altKey)) link = held = null;
  }, true);
  ["mouseup", "dragend"].forEach(function (name) {
    document.addEventListener(name, function () { setTimeout(release, 50); }, true);
  });
})();

// ---- form messages in the page's language ----
// The browser writes "Please fill out this field" in its own language, so the same checks get our own texts here.
(function () {
  var texts = {
    ar: {
      required: "هذا الحقل مطلوب.", choose: "اختر من القائمة.", tick: "ضع علامة هنا للمتابعة.",
      email: "أدخل بريداً إلكترونياً صحيحاً، مثل name@example.com.", url: "أدخل رابطاً كاملاً يبدأ بـ https://.",
      short: "الحد الأدنى لعدد الأحرف: {0}.", long: "النص أطول من المسموح.", other: "القيمة المدخلة غير صحيحة."
    },
    en: {
      required: "This field is required.", choose: "Choose from the list.", tick: "Tick this box to continue.",
      email: "Enter a valid email address, such as name@example.com.", url: "Enter a full link that starts with https://.",
      short: "Enter at least {0} characters.", long: "The text is too long.", other: "This value is not valid."
    }
  };

  function message(field) {
    var t = texts[document.documentElement.lang === "en" ? "en" : "ar"], v = field.validity;
    if (v.valueMissing) return field.type === "checkbox" ? t.tick : field.tagName === "SELECT" ? t.choose : t.required;
    if (v.typeMismatch) return field.type === "email" ? t.email : field.type === "url" ? t.url : t.other;
    if (v.tooShort) return t.short.replace("{0}", field.minLength);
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

// ---- the box shown when the connection to the server is lost (Components/ReconnectBox.razor) ----
// Blazor tells the box its state; the listener is on the document because this file runs before the page is there.
(function () {
  function box() { return document.getElementById("components-reconnect-modal"); }

  function whenVisible() { if (document.visibilityState === "visible") retry(); }

  // reconnect() answers false when the server is there but no longer knows this page: then it is loaded again
  async function retry() {
    document.removeEventListener("visibilitychange", whenVisible);
    try {
      if (await Blazor.reconnect()) return;
      if (await Blazor.resumeCircuit()) box().close();
      else location.reload();
    } catch (e) {
      document.addEventListener("visibilitychange", whenVisible); // the server cannot be reached yet
    }
  }

  async function resume() {
    try { if (!await Blazor.resumeCircuit()) location.reload(); }
    catch (e) { location.reload(); }
  }

  document.addEventListener("components-reconnect-state-changed", function (e) {
    var state = e.detail.state;
    if ((state === "show" || state === "paused") && !box().open) box().showModal();
    else if (state === "hide") box().close();
    else if (state === "failed") document.addEventListener("visibilitychange", whenVisible);
    else if (state === "rejected") location.reload();
  }, true);

  document.addEventListener("cancel", function (e) { if (e.target === box()) e.preventDefault(); }, true); // Esc would hide it
  document.addEventListener("click", function (e) {
    var button = e.target.closest && e.target.closest("[data-reconnect]");
    if (button) (button.dataset.reconnect === "resume" ? resume : retry)();
  });
})();
