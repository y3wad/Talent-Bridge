using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The language of the site (D95): the choice, the dates and numbers, and the names of the categories.</summary>
public class LanguageTests
{
    private static LanguageState On(string language)
    {
        var state = new LanguageState();
        state.OpenPage(translated: true);
        state.SetLanguage(language);
        return state;
    }

    [Fact]
    public void Arabic_is_the_default_and_the_answer_to_anything_unknown()
    {
        var state = new LanguageState();
        state.OpenPage(translated: true);
        Assert.Equal("ar", state.Current);
        state.SetLanguage("fr");
        Assert.Equal("ar", state.Current);
        state.SetLanguage(null); // nothing saved in the browser yet
        Assert.Equal("نعم", state.T("نعم", "Yes"));
    }

    [Fact]
    public void English_is_shown_only_on_a_translated_page_and_the_choice_is_kept()
    {
        var state = On("en");
        Assert.Equal("Yes", state.T("نعم", "Yes"));

        state.OpenPage(translated: false);
        Assert.Equal(("en", "ar"), (state.Language, state.Current));
        Assert.Equal("نعم", state.T("نعم", "Yes"));

        state.OpenPage(translated: true);
        Assert.Equal("en", state.Current);
    }

    [Fact]
    public void Only_a_real_change_redraws_the_page()
    {
        var state = On("ar");
        var redraws = 0;
        state.Changed += () => redraws++;

        state.SetLanguage("ar");
        state.OpenPage(translated: false); // Arabic before and after
        Assert.Equal(0, redraws);

        state.SetLanguage("en");
        state.OpenPage(translated: true);
        Assert.Equal(2, redraws);
    }

    [Fact]
    public void Dates_times_and_numbers_follow_the_language()
    {
        var (arabic, english) = (On("ar"), On("en"));
        var date = new DateTime(2026, 12, 6, 22, 24, 0);

        Assert.Equal("6 كانون الأول 2026", arabic.Date(date));
        Assert.Equal("6 December 2026", english.Date(date));
        Assert.Equal("10:24 م", arabic.Time(TimeOnly.FromDateTime(date)));
        Assert.Equal("10:24 pm", english.Time(TimeOnly.FromDateTime(date)));
        Assert.Equal("1,234,567", arabic.Number(1234567)); // the digits the site uses in both languages
        Assert.Equal("1,234,567", english.Number(1234567));
    }

    [Fact]
    public void Every_default_category_has_an_arabic_name()
    {
        // the list the backend seeds, read from its source so the two cannot drift apart
        var source = File.ReadAllText(Path.Combine(RazorText.Repository, "backend", "Challenges", "CategoryService.cs"));
        var defaults = Regex.Match(source, @"Defaults =\s*\[(.*?)\];", RegexOptions.Singleline).Groups[1].Value;
        var names = Regex.Matches(defaults, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(27, names.Count);
        Assert.Equal(names.Order(), CategoryNames.Arabic.Keys.Order());
        Assert.All(CategoryNames.Arabic.Values, name => Assert.True(RazorText.HasArabic(name)));
        Assert.Equal(27, CategoryNames.Arabic.Values.Distinct().Count());
    }

    [Fact]
    public void Every_skill_the_list_starts_with_has_an_arabic_name_or_is_the_same_in_both_languages()
    {
        var source = File.ReadAllText(Path.Combine(RazorText.Repository, "backend", "Students", "SkillCatalog.cs"));
        var lists = source[source.IndexOf("General =", StringComparison.Ordinal)..source.IndexOf("IReadOnlyList<string> All", StringComparison.Ordinal)];
        var names = Regex.Matches(lists, "(\\[?)\"([^\"]+)\"").Where(m => m.Groups[1].Length == 0).Select(m => m.Groups[2].Value).ToHashSet(StringComparer.OrdinalIgnoreCase); // ["…"] is a field

        Assert.True(names.Count > 200, $"Only {names.Count} skills were found in the backend's list.");
        Assert.Equal(names.Order(), SkillNames.Arabic.Keys.Concat(SkillNames.SameInBoth).Order());
        Assert.All(SkillNames.Arabic.Values, name => Assert.True(RazorText.HasArabic(name)));
        Assert.Equal(SkillNames.Arabic.Count, SkillNames.Arabic.Values.Distinct().Count());
    }

    [Fact]
    public void A_skill_is_arabic_only_on_the_screen_and_one_of_a_challenge_is_shown_as_typed()
    {
        Assert.Equal("تحليل البيانات", On("ar").Skill("data analysis"));
        Assert.Equal("Data analysis", On("en").Skill("Data analysis"));
        Assert.Equal("Python", On("ar").Skill("Python"));
        Assert.Equal("Falconry", On("ar").Skill("Falconry"));

        // The same skill typed in Arabic, with other letters and spaces, is the one of the list.
        Assert.Equal("Data analysis", SkillNames.Stored(" تحليل  البيانات "));
        Assert.Equal("Statistics", SkillNames.Stored("الاحصاء"));
        Assert.Equal("صيد الصقور", SkillNames.Stored("صيد الصقور"));
    }

    [Fact]
    public void A_category_is_arabic_only_on_the_screen_and_an_admins_own_is_shown_as_typed()
    {
        Assert.Equal("الأمن السيبراني", On("ar").Category("Cybersecurity"));
        Assert.Equal("Cybersecurity", On("en").Category("Cybersecurity"));
        Assert.Equal("Marine Science", On("ar").Category("Marine Science"));
        Assert.Equal("علوم البحار", On("en").Category("علوم البحار"));
    }

    [Fact]
    public async Task The_switch_marks_the_chosen_language()
    {
        await using var rig = new PageRig("en");
        var html = await rig.DrawPageAsync(typeof(Home));

        Assert.Matches("""lang="en"[^>]*aria-pressed="true""", html);
        Assert.Matches("""lang="ar"[^>]*aria-pressed="false""", html);
    }
}
