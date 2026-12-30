using System.Text.RegularExpressions;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>Times, numbers with their nouns, names of the API's values and pictures, as the pages show them (D101).</summary>
public class FormatTests
{
    private static LanguageState On(string language)
    {
        var state = new LanguageState();
        state.OpenPage(translated: true);
        state.SetLanguage(language);
        return state;
    }

    private static VisitorClock ClockAt(string utc, string? zone)
    {
        var clock = new VisitorClock(new ManualTime(DateTimeOffset.Parse(utc)));
        clock.SetZone(zone);
        return clock;
    }

    // ---------- the visitor's time ----------

    [Theory]
    [InlineData("Asia/Amman", "2026-12-31 00:59")]
    [InlineData("Europe/London", "2026-12-30 21:59")]
    [InlineData("America/New_York", "2026-12-30 16:59")]
    [InlineData(null, "2026-12-31 00:59")]            // the browser said nothing: Jordan
    [InlineData("Nowhere/Unknown", "2026-12-31 00:59")]
    public void A_time_is_shown_in_the_browsers_time_zone(string? zone, string local)
    {
        var clock = ClockAt("2026-12-26T10:00:00Z", zone);

        Assert.Equal(local, clock.ToLocal(new DateTime(2026, 12, 30, 21, 59, 0, DateTimeKind.Utc)).ToString("yyyy-MM-dd HH:mm"));
    }

    [Theory]
    [InlineData("Asia/Amman", "2026-12-31 23:59", "2026-12-31 20:59")]
    [InlineData("Europe/Berlin", "2026-07-01 12:00", "2026-07-01 10:00")] // summer time
    [InlineData("Europe/Berlin", "2026-03-29 02:30", "2026-03-29 01:30")] // skipped by the clock change: 03:30
    public void A_typed_time_is_sent_as_utc(string zone, string typed, string utc)
    {
        var sent = ClockAt("2026-01-01T00:00:00Z", zone).ToUtc(DateTime.Parse(typed));

        Assert.Equal((utc, DateTimeKind.Utc), (sent.ToString("yyyy-MM-dd HH:mm"), sent.Kind));
    }

    [Fact]
    public void Dates_and_deadlines_follow_the_language()
    {
        var date = new DateTime(2026, 12, 29, 23, 59, 0);

        Assert.Equal("الثلاثاء 29 كانون الأول 2026", On("ar").LongDate(date));
        Assert.Equal("Tuesday 29 December 2026", On("en").LongDate(date));
        Assert.Equal("29 كانون الأول 2026، 11:59 م", On("ar").DateAndTime(date));
        Assert.Equal("29 December 2026, 11:59 pm", On("en").DateAndTime(date));
    }

    // ---------- numbers with a noun ----------

    [Theory]
    [InlineData(0, "0 يوم", "0 days")]
    [InlineData(1, "يوم واحد", "1 day")]
    [InlineData(2, "يومان", "2 days")]
    [InlineData(3, "3 أيام", "3 days")]
    [InlineData(10, "10 أيام", "10 days")]
    [InlineData(11, "11 يوماً", "11 days")]
    [InlineData(99, "99 يوماً", "99 days")]
    [InlineData(100, "100 يوم", "100 days")]
    [InlineData(102, "102 يوم", "102 days")]
    [InlineData(103, "103 أيام", "103 days")]
    [InlineData(1250, "1,250 يوماً", "1,250 days")]
    public void A_noun_takes_the_form_of_its_number(int number, string arabic, string english) =>
        Assert.Equal((arabic, english), (On("ar").Count(number, Noun.Day), On("en").Count(number, Noun.Day)));

    [Theory]
    [InlineData("2.23:59:00", "2 days")] // rounded down
    [InlineData("1.00:00:00", "1 day")]
    [InlineData("23:59:59", "23 hours")]
    [InlineData("01:00:00", "1 hour")]
    [InlineData("00:59:59", "59 minutes")]
    [InlineData("00:00:20", "1 minute")]
    public void The_time_left_is_never_more_than_there_is(string time, string shown) =>
        Assert.Equal(shown, On("en").Duration(TimeSpan.Parse(time)));

    [Theory]
    [InlineData(2, 5, "من 2 إلى 5 أعضاء", "2 to 5 members")]
    [InlineData(3, 3, "3 أعضاء", "3 members")]
    [InlineData(1, 5, "حتى 5 أعضاء", "up to 5 members")]
    [InlineData(null, 5, "حتى 5 أعضاء", "up to 5 members")]
    [InlineData(1, 1, "مشاركة فردية", "One person")]
    [InlineData(2, null, "عضوان على الأقل", "at least 2 members")]
    [InlineData(1, null, "أي عدد", "any size")]
    [InlineData(null, null, "أي عدد", "any size")]
    public void The_size_of_a_team_is_written_out(int? min, int? max, string arabic, string english) =>
        Assert.Equal((arabic, english), (On("ar").TeamSize(min, max), On("en").TeamSize(min, max)));

    // ---------- the API's values ----------

    [Fact]
    public void Every_value_has_a_name_in_both_languages()
    {
        string[] Names(LanguageState l) =>
        [
            .. Enum.GetValues<ChallengeDifficulty>().Select(l.Label), .. Enum.GetValues<TeamStage>().Select(l.Label),
            .. Enum.GetValues<SubmissionStatus>().Select(l.Label), .. Enum.GetValues<MemberRole>().Select(l.Label),
            .. Enum.GetValues<RewardType>().Select(l.Label),
        ];

        Assert.All(Names(On("ar")), name => Assert.True(RazorText.HasArabic(name), name));
        Assert.All(Names(On("en")), name => Assert.False(RazorText.HasArabic(name), name));
        Assert.Equal(On("en").Label(SubmissionStatus.UnderReview), On("en").Label(SubmissionStatus.Evaluated)); // the score is not ready for the team (D48)
    }

    // ---------- pictures ----------

    [Fact]
    public void Every_default_category_has_a_picture() =>
        Assert.Equal(CategoryNames.Arabic.Keys.Order(), CategoryArt.Pictures.Keys.Order());

    [Fact]
    public void A_category_that_an_admin_added_gets_the_general_picture()
    {
        Assert.Equal("target", CategoryArt.Of("Astronomy").Icon);
        Assert.Equal("target", CategoryArt.Of(null).Icon);
        Assert.Equal("brain", CategoryArt.Of("data science and artificial intelligence").Icon);
    }

    [Fact]
    public void Every_icon_that_is_used_exists()
    {
        var icons = Regex.Matches(File.ReadAllText(Path.Combine(RazorText.Frontend, "wwwroot", "icons.svg")), "<symbol id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        var used = Directory.EnumerateFiles(Path.Combine(RazorText.Frontend, "Components"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), "<Icon Name=\"([a-z0-9-]+)\"").Select(m => m.Groups[1].Value))
            .Concat(CategoryArt.Pictures.Values.Select(p => p.Icon));

        Assert.Empty(used.Distinct().Except(icons));
    }

    [Theory]
    [InlineData("الجامعة الأردنية", "ج")] // without the article
    [InlineData("الي", "ا")]             // too short to have one
    [InlineData("شركة أفق", "ش")]
    [InlineData("example Company", "E")]
    [InlineData("\"3D\" Team", "3")]
    [InlineData("", "؟")]
    [InlineData(null, "؟")]
    public void A_name_is_shown_as_its_first_letter(string? name, string letter) => Assert.Equal(letter, Initial.Of(name));

    /// <summary>The first and the last name (D124). Between them stands a character that keeps two Arabic letters apart.</summary>
    [Theory]
    [InlineData("Sara Ahmad", "S\u200CA")]
    [InlineData("sara mahmoud al ahmad", "S\u200CA")]
    [InlineData("يزن محمد العبادي", "ي\u200Cع")]
    [InlineData("  Omar  ", "O")]
    [InlineData("Omar -", "O")]
    [InlineData("omar@uni.example", "O")]
    [InlineData("", "؟")]
    [InlineData(null, "؟")]
    public void A_person_is_shown_with_two_initials(string? name, string initials) => Assert.Equal(initials, Initial.Person(name));

    [Fact]
    public void The_same_thing_always_has_the_same_colour() =>
        Assert.Equal(Initial.Color("sara@uni.example"), Initial.Color("sara@uni.example"));

    // ---------- addresses ----------

    [Fact]
    public void An_address_leaves_out_what_is_missing()
    {
        Assert.Equal("challenges", Query.Of("challenges", new() { ["search"] = null, ["skill"] = "" }));
        Assert.Equal("challenges?search=%D9%85%D8%B6%D8%AE%D8%A9%20%26%20C%2B%2B&page=2", Query.Of("challenges", new() { ["search"] = "مضخة & C++", ["category"] = null, ["page"] = 2 }));
    }
}
