namespace TalentBridge.Data;

/// <summary>
/// Arabic names of the platform's 27 default categories (D34, D95). The database keeps the English names, because the
/// AI service matches on them, so they are translated only on the screen, with <c>L.Category(name)</c>.
/// </summary>
public static class CategoryNames
{
    // The keys are CategorySeeder.Defaults in backend/Challenges/CategoryService.cs; a test compares the two lists.
    public static readonly IReadOnlyDictionary<string, string> Arabic = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Computer Science"] = "علم الحاسوب",
        ["Software Engineering"] = "هندسة البرمجيات",
        ["Computer Engineering"] = "هندسة الحاسوب",
        ["Data Science and Artificial Intelligence"] = "علم البيانات والذكاء الاصطناعي",
        ["Cybersecurity"] = "الأمن السيبراني",
        ["Information Systems"] = "نظم المعلومات",
        ["Electrical Engineering"] = "الهندسة الكهربائية",
        ["Mechanical Engineering"] = "الهندسة الميكانيكية",
        ["Civil Engineering"] = "الهندسة المدنية",
        ["Industrial Engineering"] = "الهندسة الصناعية",
        ["Chemical Engineering"] = "الهندسة الكيميائية",
        ["Architecture"] = "هندسة العمارة",
        ["Business Administration"] = "إدارة الأعمال",
        ["Accounting and Finance"] = "المحاسبة والتمويل",
        ["Marketing"] = "التسويق",
        ["Economics"] = "الاقتصاد",
        ["Pharmacy"] = "الصيدلة",
        ["Medicine"] = "الطب",
        ["Nursing"] = "التمريض",
        ["Dentistry"] = "طب الأسنان",
        ["Biology"] = "الأحياء",
        ["Chemistry"] = "الكيمياء",
        ["Law"] = "القانون",
        ["Graphic Design"] = "التصميم الجرافيكي",
        ["Media and Communication"] = "الإعلام والاتصال",
        ["Education"] = "التربية",
        ["Languages and Translation"] = "اللغات والترجمة",
    };

    /// <summary>The Arabic name of a default category; any other name as it was typed.</summary>
    public static string InArabic(string storedName) => Arabic.GetValueOrDefault(storedName.Trim(), storedName);
}
