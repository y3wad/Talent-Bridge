using System.Globalization;

namespace TalentBridge.Services;

/// <summary>
/// The site's language for this visitor, Arabic or English (D95). Pages, layouts and shared components write every
/// text as <c>L.T("عربي", "English")</c> and get <c>L</c> from <c>TranslatedComponent</c>, which redraws them when the
/// language changes. The choice is kept in the browser under "tb-language" (Shared/PageLanguage.razor, js/app.js).
/// </summary>
public sealed class LanguageState
{
    public const string Arabic = "ar";
    public const string English = "en";

    /// <summary>The key of the choice in the browser's local storage (js/app.js reads the same one).</summary>
    public const string StorageKey = "tb-language";

    /// <summary>The languages of the switch, each named in its own language, with a short form for phones.</summary>
    public static readonly (string Code, string Name, string Short)[] Choices =
    [
        (Arabic, "العربية", "ع"),
        (English, "English", "EN"),
    ];

    // Jordanian month names (كانون الأول) with the digits and separators the site uses everywhere (1,234.5).
    private static readonly CultureInfo ArabicCulture = ArabicWithLatinDigits();
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-GB");

    /// <summary>The language the visitor chose: "ar" or "en".</summary>
    public string Language { get; private set; } = Arabic;

    /// <summary>True while the open page is marked <see cref="TranslatedAttribute"/>. Other pages stay fully Arabic.</summary>
    public bool PageTranslated { get; private set; }

    /// <summary>English is shown only when it was chosen and the open page has it, so a page is never mixed.</summary>
    public bool IsEnglish => Language == English && PageTranslated;

    /// <summary>The language on the screen now; the direction of the page follows it.</summary>
    public string Current => IsEnglish ? English : Arabic;

    public CultureInfo Culture => IsEnglish ? EnglishCulture : ArabicCulture;

    /// <summary>Raised when the choice or the language on the screen changes.</summary>
    public event Action? Changed;

    public string T(string arabic, string english) => IsEnglish ? english : arabic;

    /// <summary>26 كانون الأول 2026, or 26 December 2026.</summary>
    public string Date(DateTime value) => value.ToString("d MMMM yyyy", Culture);
    public string Date(DateOnly value) => value.ToString("d MMMM yyyy", Culture);

    /// <summary>10:24 ص, or 10:24 am.</summary>
    public string Time(TimeOnly value) => value.ToString("h:mm tt", Culture);

    /// <summary>الثلاثاء 29 كانون الأول 2026, or Tuesday 29 December 2026.</summary>
    public string LongDate(DateTime value) => value.ToString("dddd d MMMM yyyy", Culture);

    /// <summary>A date with its time, for deadlines: 30 كانون الأول 2026، 11:59 م, or 30 December 2026, 11:59 pm.</summary>
    public string DateAndTime(DateTime value) => $"{Date(value)}{T("،", ",")} {Time(TimeOnly.FromDateTime(value))}";

    /// <summary>1,234 in both languages.</summary>
    public string Number(long value) => value.ToString("N0", Culture);

    /// <summary>A wait, rounded up: 45 seconds, 14 minutes, 5 hours. In Arabic for use after "بعد": بعد دقيقتين، بعد 14 دقيقة.</summary>
    public string WaitTime(TimeSpan wait)
    {
        var seconds = (long)Math.Ceiling(wait.TotalSeconds);
        var minutes = (long)Math.Ceiling(seconds / 60.0);
        return seconds <= 60 ? Count(seconds, "ثانية", "ثانيتين", "ثوانٍ", "second")
            : minutes < 90 ? Count(minutes, "دقيقة", "دقيقتين", "دقائق", "minute")
            : Count((long)Math.Ceiling(minutes / 60.0), "ساعة", "ساعتين", "ساعات", "hour");
    }

    private string Count(long n, string one, string two, string few, string english) =>
        IsEnglish ? $"{Number(n)} {english}{(n == 1 ? "" : "s")}"
        : n switch { 1 => one, 2 => two, >= 3 and <= 10 => $"{Number(n)} {few}", _ => $"{Number(n)} {one}" };

    /// <summary>A number with its noun: 3 أيام, or 3 days.</summary>
    public string Count(long number, Noun noun) => IsEnglish ? noun.InEnglish(number) : noun.InArabic(number);

    /// <summary>How long until then, in days, or in hours and minutes on the last day. Rounded down, so nobody counts on time that is not there.</summary>
    public string Duration(TimeSpan time) =>
        time >= TimeSpan.FromDays(1) ? Count((long)time.TotalDays, Noun.Day)
        : time >= TimeSpan.FromHours(1) ? Count((long)time.TotalHours, Noun.Hour)
        : Count(Math.Max(1, (long)time.TotalMinutes), Noun.Minute);

    /// <summary>
    /// A category's name on the screen: Arabic for the platform's own ones. A category an Admin added or renamed is
    /// shown as typed. Send and compare the stored name, never this one: the AI service matches on it.
    /// </summary>
    public string Category(string storedName) => IsEnglish ? storedName : Data.CategoryNames.InArabic(storedName);

    /// <summary>A skill's name on the screen (D102): as with <see cref="Category"/>, send and compare the stored name.</summary>
    public string Skill(string storedName) => IsEnglish ? storedName : Data.SkillNames.InArabic(storedName);

    /// <summary>The visitor's choice. Anything but "en" is Arabic, the default.</summary>
    public void SetLanguage(string? language)
    {
        var chosen = language == English ? English : Arabic;
        if (chosen == Language)
            return;
        Language = chosen;
        Changed?.Invoke();
    }

    /// <summary>Called for each page that opens, before it is drawn (Shared/PageLanguage.razor).</summary>
    public void OpenPage(bool translated)
    {
        if (translated == PageTranslated)
            return;
        PageTranslated = translated;
        if (Language == English)
            Changed?.Invoke();
    }

    private static CultureInfo ArabicWithLatinDigits()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("ar-JO").Clone();
        culture.NumberFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        return CultureInfo.ReadOnly(culture);
    }
}
