namespace TalentBridge.Data;

public static class ArabicText
{
    /// <summary>
    /// Text as it is compared in searches: Arabic letters that are often typed for one another become one
    /// (أ إ آ → ا, ة → ه, ى → ي), so "الاردنية" also finds "الأردنية".
    /// </summary>
    public static string ForSearch(string text) =>
        text.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ة', 'ه').Replace('ى', 'ي').Trim();
}
