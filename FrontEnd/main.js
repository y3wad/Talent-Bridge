// Draw the icons: every <i data-lucide="name"> becomes an icon
lucide.createIcons();

// Eye button in password fields: show / hide the password
document.querySelectorAll("[data-eye]").forEach(function (button) {
  button.addEventListener("click", function () {
    const input = button.parentElement.querySelector("input");
    const isHidden = input.type === "password";
    input.type = isHidden ? "text" : "password";
    button.innerHTML = isHidden ? '<i data-lucide="eye-off"></i>' : '<i data-lucide="eye"></i>';
    lucide.createIcons();
  });
});

// Sidebar on small screens: the menu button opens it, clicking outside closes it
const sidebar = document.getElementById("sidebar");
const sidebarShade = document.getElementById("sidebarShade");

document.querySelectorAll("[data-sidebar-toggle]").forEach(function (button) {
  button.addEventListener("click", function () {
    sidebar.classList.add("open");
    sidebarShade.classList.add("open");
  });
});

if (sidebarShade) {
  sidebarShade.addEventListener("click", function () {
    sidebar.classList.remove("open");
    sidebarShade.classList.remove("open");
  });
}

// ================= Settings: dark mode + language =================
// The choice is saved in the browser (localStorage) so every page remembers it.
function save(key, value) {
  try { localStorage.setItem(key, value); } catch (e) { /* storage blocked */ }
}
function load(key) {
  try { return localStorage.getItem(key); } catch (e) { return null; }
}

// ---- Dark mode ----
function setTheme(theme) {
  if (theme === "dark") document.documentElement.setAttribute("data-theme", "dark");
  else document.documentElement.removeAttribute("data-theme");
  save("tb-theme", theme);
}

// ---- Language ----
// Elements with data-en="..." have an English text; the Arabic one is kept in data-ar.
// Pages without English texts yet stay in Arabic.
function setLanguage(lang) {
  const texts = document.querySelectorAll("[data-en]");
  const placeholders = document.querySelectorAll("[data-en-ph]");
  if (texts.length === 0) return;

  texts.forEach(function (el) {
    if (!el.dataset.ar) el.dataset.ar = el.textContent;
    el.textContent = lang === "en" ? el.dataset.en : el.dataset.ar;
  });
  placeholders.forEach(function (el) {
    if (!el.dataset.arPh) el.dataset.arPh = el.placeholder;
    el.placeholder = lang === "en" ? el.dataset.enPh : el.dataset.arPh;
  });

  document.documentElement.lang = lang;
  document.documentElement.dir = lang === "en" ? "ltr" : "rtl";
}

// put back the saved language
const savedLang = load("tb-lang") || "ar";
if (savedLang === "en") setLanguage("en");

// the option cards on the settings page
document.querySelectorAll('input[name="theme"]').forEach(function (radio) {
  radio.checked = radio.value === (load("tb-theme") || "light");
  radio.addEventListener("change", function () { setTheme(radio.value); });
});
document.querySelectorAll('input[name="lang"]').forEach(function (radio) {
  radio.checked = radio.value === savedLang;
  radio.addEventListener("change", function () {
    setLanguage(radio.value);
    save("tb-lang", radio.value);
  });
});

// Settings menu: the clicked link becomes the active one
document.querySelectorAll(".settings-menu a").forEach(function (link) {
  link.addEventListener("click", function () {
    document.querySelectorAll(".settings-menu a").forEach(function (a) { a.classList.remove("active"); });
    link.classList.add("active");
  });
});
