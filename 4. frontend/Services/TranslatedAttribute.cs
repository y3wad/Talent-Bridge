namespace TalentBridge.Services;

/// <summary>
/// Marks a page whose every text is in both languages (D95): <c>@attribute [Translated]</c>. A page without it is
/// shown in Arabic, right to left, layout included, whatever the visitor chose. <c>TranslationTests</c> checks the
/// marked pages.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class TranslatedAttribute : Attribute
{
    public static bool IsOn(Type? page) => page?.IsDefined(typeof(TranslatedAttribute), inherit: false) == true;
}
