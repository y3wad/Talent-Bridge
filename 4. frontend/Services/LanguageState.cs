namespace TalentBridge.Services;

/// <summary>
/// Remembers the chosen language (Arabic or English) for this visitor.
/// Only pages that have English texts turn it on (TranslatedPage = true), for now just Settings.
/// Components call T("عربي", "English") to get the text in the current language.
/// </summary>
public class LanguageState
{
    /// "ar" or "en" — the language the user chose in Settings.
    public string Language { get; private set; } = "ar";

    /// True while a page that has English texts is open.
    public bool TranslatedPage { get; private set; }

    /// English is shown only when it is chosen AND the open page has English texts.
    public bool IsEnglish => Language == "en" && TranslatedPage;

    /// Raised when something changes, so the layout can redraw itself.
    public event Action? Changed;

    public string T(string arabic, string english) => IsEnglish ? english : arabic;

    public void SetLanguage(string language)
    {
        Language = language == "en" ? "en" : "ar";
        Changed?.Invoke();
    }

    public void SetTranslatedPage(bool value)
    {
        if (TranslatedPage == value) return;
        TranslatedPage = value;
        Changed?.Invoke();
    }
}
