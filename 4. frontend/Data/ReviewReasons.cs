namespace TalentBridge.Data;

/// <summary>
/// Why a challenge was blocked, and what the checks noticed: the rules of the backend (ChallengeRules.cs) and the notes of
/// the text AI (tasks.py), in the language of the page. What an Admin wrote is shown as it is. A test compares the texts
/// with both sources.
/// </summary>
public static class ReviewReasons
{
    private static readonly Dictionary<string, string> Arabic = new()
    {
        // the rules of the template
        ["Missing required skills"] = "لم تُحدَّد المهارات المطلوبة",
        ["Description too short (at least {words} words)"] = "الوصف قصير جداً (أقله {words} كلمة)",
        ["Goals too short (at least {words} words)"] = "نص الغاية قصير جداً (أقله {words} كلمة)",
        ["At least {count} objectives"] = "عدد الأهداف أقل من {count}",
        ["Objective {number} too short (at least {words} words)"] = "الهدف رقم {number} قصير جداً (أقله {words} كلمات)",
        ["At least {count} evaluation criteria"] = "عدد معايير التقييم أقل من {count}",
        ["Placeholder text in {section}"] = "نص مؤقت أو بلا معنى في: {section}",
        ["Repeated item in {section}"] = "بند مكرر في: {section}",
        ["Same text in {first} and {second}"] = "النص نفسه في: {first}، {second}",
        ["Low-effort challenge"] = "التحدي ينقصه التوضيح",

        // the text AI
        ["This challenge is nearly identical to another open challenge of your organization."] = "يكاد هذا التحدي يطابق تحدياً مفتوحاً آخر للجهة نفسها.",
        ["The description contains placeholder or filler text."] = "في الوصف نص مؤقت أو بلا معنى.",
        ["The description contains long runs of a repeated character."] = "في الوصف حرف مكرر مرات كثيرة متتالية.",
        ["The description repeats the same few words."] = "يكرر الوصف الكلمات القليلة نفسها.",
        ["The description is vague or does not seem to match the title."] = "الوصف غامض، أو لا يبدو أنه يناسب العنوان.",
        ["The deliverables do not seem to match the description."] = "لا يبدو أن المطلوب تسليمه يناسب الوصف.",
        ["Nearly identical to challenge {id} of another organization."] = "يكاد يطابق التحدي {id} من جهة أخرى.",
    };

    private static readonly Dictionary<string, string> Sections = new()
    {
        ["Title"] = "العنوان",
        ["Description"] = "الوصف",
        ["Goals"] = "الغاية",
        ["Objectives"] = "الأهداف",
        ["Deliverables"] = "المطلوب تسليمه",
        ["Evaluation criteria"] = "معايير التقييم",
    };

    private static readonly FilledTexts Texts = new(Arabic);

    /// <summary>A part of the challenge's template in Arabic; any other text stays as it is.</summary>
    public static string Section(string name) => Sections.GetValueOrDefault(name, name);

    /// <summary>The English texts that have an Arabic one.</summary>
    public static IEnumerable<string> Known => Arabic.Keys;

    /// <summary>The reasons one by one; the backend sends them in one text.</summary>
    public static IReadOnlyList<string> Of(string? reasons, bool english) => string.IsNullOrWhiteSpace(reasons)
        ? []
        : reasons.Split("; ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(reason => english ? reason : Texts.Find(reason, Section) ?? reason)
            .ToList();
}
