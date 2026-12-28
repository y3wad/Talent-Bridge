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

    [Fact]
    public async Task A_name_in_a_list_is_found_in_both_languages()
    {
        await using var rig = new PageRig("en");
        rig.Language.OpenPage(translated: true);

        var html = await rig.DrawAsync(builder =>
        {
            builder.OpenComponent<SearchSelect>(0);
            builder.AddComponentParameter(1, nameof(SearchSelect.List), "universities");
            builder.AddComponentParameter(2, nameof(SearchSelect.Value), "جامعة اليرموك");
            builder.CloseComponent();
        });

        Assert.Contains("value=\"Yarmouk University\"", html);
        Assert.All(Lists.Universities.Concat(Lists.Majors), item =>
        {
            Assert.True(RazorText.HasArabic(item.Arabic));
            Assert.False(RazorText.HasArabic(item.English));
        });
    }
}
