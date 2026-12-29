using System.Net;
using System.Text.Json;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>A student's skills and the setup after the first sign-in (D102): the search in both languages, the walkthrough, the reminder and the profile.</summary>
public class StudentSetupTests
{
    private const string Mine = StudentProfileResponse.Path, Saved = StudentProfileResponse.SkillsPath, Suggestions = StudentProfileResponse.SuggestionsPath,
        Finished = StudentProfileResponse.FinishPath, Skills = "api/skills", Colleges = "api/universities/1/colleges", MyMajor = "api/students/me/major";

    private static StudentProfileResponse New(params string[] skills) => Samples.Profile(skills) with { SetupCompleted = false };

    private static StudentRig Rig(string language = LanguageState.English, bool majors = false)
    {
        var rig = new StudentRig(language).Answer(Mine, New() with { MayChooseMajor = majors }).Answer(Suggestions, new[] { "Data analysis", "Python" }).Answer(Colleges, new[]
        {
            new CollegeOption(3, "Science", [new MajorOption(30, "Biology"), new MajorOption(31, "Chemistry")]),
        });
        // As the API does it: the names that contain the text.
        string[] list = ["Falconry", "Python", "Statistics"];
        return rig.On(Skills, request => FakeApi.Json(HttpStatusCode.OK, Samples.Json(list.Where(name =>
            name.Contains(Uri.UnescapeDataString(request.Query.Split("search=").ElementAtOrDefault(1) ?? ""), StringComparison.OrdinalIgnoreCase)).Select((name, i) => new NamedOption(i + 1, name)))));
    }

    /// <summary>The API's answer to saving: the profile with the skills that were sent.</summary>
    private static void TakesSkills(StudentRig rig, bool completed = false)
    {
        string[] now = [];
        rig.On(Saved, request =>
        {
            now = JsonDocument.Parse(request.Body).RootElement.GetProperty("skills").EnumerateArray().Select(s => s.GetString()!).ToArray();
            return FakeApi.Json(HttpStatusCode.OK, Samples.Json(Samples.Profile(now) with { SetupCompleted = completed }));
        }).On(Finished, _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(Samples.Profile(now))));
    }

    private static string[] Options<T>(IRenderedComponent<T> page) where T : IComponent =>
        [.. page.FindAll(".search-list li[role=option]").Select(o => Shown.Words(o.TextContent))];

    private static void Type<T>(IRenderedComponent<T> page, string field, string text, int options) where T : IComponent
    {
        page.WaitForAssertion(() => Assert.True(page.Has("#" + field)));
        page.Find("#" + field).Input(text);
        page.WaitForAssertion(() => Assert.Equal(options, Options(page).Length));
    }

    private static string[] Picked<T>(IRenderedComponent<T> page) where T : IComponent => [.. page.FindAll(".picked-skills li").Select(li => Shown.Words(li.TextContent))];

    // ---------- the walkthrough ----------

    [Fact]
    public void The_major_then_the_skills_then_the_end()
    {
        using var rig = Rig(majors: true).Answer(MyMajor, new StudentMajorResponse(new(31, "Chemistry"), new(3, "Science")));
        TakesSkills(rig);
        var page = rig.Open<Welcome>();

        page.WaitForAssertion(() => Assert.Equal("Step 1 of 2", page.Text(".steps")));
        Assert.Contains("Welcome, Sara Ahmad", page.Text("h1"));
        Assert.Equal("dashboard", page.FindAll(".below a").Single().GetAttribute("href")); // "Later"
        Type(page, "first-major", "chem", 1);
        page.Find(".search-list li").MouseDown();
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Equal("Step 2 of 2", page.Text(".steps")));
        Assert.Equal("31", rig.Sent(MyMajor, "majorId"));
        Assert.Equal("What are your skills?", page.Text("h1"));
        Assert.True(page.Button("Save and finish").HasAttribute("disabled")); // at least one skill
        page.WaitForAssertion(() => Assert.True(page.HasButton("Python")));
        page.Button("Python").Click();
        Assert.False(page.HasButton("Python")); // no longer suggested
        Type(page, "w-skill", "statistics", 2);
        page.Find("#w-skill").KeyDown("Enter"); // the name that starts with it comes first
        page.WaitForAssertion(() => Assert.Equal(["Python", "Statistics"], Picked(page)));
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Equal("Your profile is ready", page.Text("h1")));
        Assert.Equal("""["Python","Statistics"]""", rig.Sent(Saved, "skills"));
        Assert.Single(rig.Calls(Finished));
        Assert.Equal(["challenges", "dashboard"], page.FindAll(".one-card a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public void Without_a_list_of_majors_there_is_only_the_step_for_the_skills()
    {
        using var rig = Rig();
        var page = rig.OpenAt<Welcome>("welcome?returnUrl=challenges%2F5");

        page.WaitForAssertion(() => Assert.True(page.Has("#w-skill")));
        Assert.False(page.Has(".steps"));
        Assert.Contains("Welcome, Sara Ahmad", page.Text("h1"));
        Assert.Contains("Nobody but you sees your skills", page.Text(".lead"));
        Assert.Empty(rig.Calls(Colleges));
        Assert.Equal("challenges/5", page.Find(".below a").GetAttribute("href")); // where the student wanted to go
    }

    [Fact]
    public void A_major_that_is_not_in_the_list_does_not_stop_the_setup()
    {
        using var rig = Rig(majors: true);
        var page = rig.Open<Welcome>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("My major is not in the list")));
        page.Button("My major is not in the list").Click();

        Assert.True(page.Has("#w-skill"));
        Assert.Empty(rig.Calls(MyMajor));
    }

    [Fact]
    public void A_finished_setup_is_not_asked_again()
    {
        using var rig = Rig().Answer(Mine, Samples.Profile("Python"));
        var page = rig.OpenAt<Welcome>("welcome");
        page.WaitForAssertion(() => Assert.Equal("dashboard", rig.Address));
    }

    [Fact]
    public void A_refused_list_keeps_the_choice_and_says_why()
    {
        using var rig = Rig().Refuse(Saved, HttpStatusCode.BadRequest, "“Python” is not in the list of skills.");
        var page = rig.Open<Welcome>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Python")));
        page.Button("Python").Click();
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("“Python” is not in the list of skills.", page.Text(".api-problem")));
        Assert.Equal(["Python"], Picked(page));
        Assert.Empty(rig.Calls(Finished));
    }

    // ---------- the search ----------

    [Theory]
    [InlineData("احصا", "الإحصاءStatistics|الإحصاء الحيويBiostatistics")] // ا for إ, and a part of the word
    [InlineData("statis", "الإحصاءStatistics|الإحصاء الحيويBiostatistics")]
    public void A_skill_is_found_by_its_name_in_either_language(string typed, string found)
    {
        using var rig = Rig(LanguageState.Arabic);
        var page = rig.Open<Welcome>();
        Type(page, "w-skill", typed, 2);
        Assert.Equal(found.Split('|'), Options(page));
        page.Find("#w-skill").KeyDown("Enter");

        page.WaitForAssertion(() => Assert.Equal(["الإحصاء"], Picked(page)));
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Equal("""["Statistics"]""", rig.Sent(Saved, "skills"))); // the stored name
    }

    [Fact]
    public void A_whole_name_in_the_other_language_counts_as_picked_but_a_new_skill_does_not()
    {
        using var rig = Rig(LanguageState.Arabic);
        var page = rig.Open<Welcome>();
        Type(page, "w-skill", "time management", 1);
        page.Find("#w-skill").Blur();
        page.WaitForAssertion(() => Assert.Equal(["إدارة الوقت"], Picked(page)));

        Type(page, "w-skill", "سفر عبر الزمن", 0);
        Assert.False(page.Has(".search-other")); // no line to add it
        page.Find("#w-skill").Blur();
        page.WaitForAssertion(() => Assert.True(page.Has(".field-problem")));
        page.Find("form").Submit();
        Assert.Empty(rig.Calls(Saved));
    }

    [Fact]
    public void A_challenges_own_skill_is_found_through_the_api_and_at_most_twenty_are_picked()
    {
        var nineteen = SkillNames.Arabic.Keys.Take(19).ToArray();
        using var rig = Rig().Answer(Mine, New(nineteen));
        var page = rig.Open<Welcome>();
        Type(page, "w-skill", "falc", 1);
        Assert.Contains("19 of 20", page.Text("label"));
        page.Find("#w-skill").KeyDown("Enter");

        page.WaitForAssertion(() => Assert.Equal(20, Picked(page).Length));
        Assert.False(page.Has("#w-skill") || page.Has(".offered"));
    }

    // ---------- the reminder and the profile ----------

    [Theory]
    [InlineData(LanguageState.Arabic, "أكمل ملفك")]
    [InlineData(LanguageState.English, "Complete your profile")]
    public void The_home_page_reminds_of_an_unfinished_setup(string language, string text)
    {
        using var rig = Rig(language, majors: true);
        var page = rig.Open<Dashboard>();
        page.WaitForAssertion(() => Assert.Contains(text, page.Text(".setup-card")));
        Assert.Equal("welcome", page.Find(".setup-card a").GetAttribute("href"));
        Assert.False(page.Has("#first-major")); // the setup asks for it
    }

    [Fact]
    public void The_profile_shows_the_skills_and_changes_them()
    {
        using var rig = Rig().Answer(Mine, Samples.Profile("Python", "Data analysis"));
        TakesSkills(rig, completed: true);
        var page = rig.Open<Profile>();
        page.WaitForAssertion(() => Assert.Equal(["Data analysis", "Python"], Picked(page)));
        Assert.Contains("Nobody but you sees your skills.", page.Text());

        page.Button("Change the skills").Click();
        page.Button("Remove Python").Click();
        page.Button("Cancel").Click();
        Assert.Equal(["Data analysis", "Python"], Picked(page));

        page.Button("Change the skills").Click();
        page.Button("Remove Python").Click();
        page.Find(".skills-form").Submit();
        page.WaitForAssertion(() => Assert.Contains("Your skills are saved.", page.Text()));
        Assert.Equal(["Data analysis"], Picked(page));
        Assert.Equal("""["Data analysis"]""", rig.Sent(Saved, "skills"));
        Assert.Empty(rig.Calls(Finished)); // the setup was finished before
    }

    [Fact]
    public void Skills_chosen_on_the_profile_finish_the_setup()
    {
        using var rig = Rig();
        TakesSkills(rig);
        var page = rig.Open<Profile>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Choose skills")));
        page.Button("Choose skills").Click();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Data analysis")));
        page.Button("Data analysis").Click();
        page.Find(".skills-form").Submit();

        page.WaitForAssertion(() => Assert.Equal(["Data analysis"], Picked(page)));
        Assert.Single(rig.Calls(Finished));
    }

    // ---------- after the sign-in ----------

    [Theory]
    [InlineData(true, "Student", "login", "welcome")]
    [InlineData(true, "Student", "login?returnUrl=challenges%2F5", "welcome?returnUrl=challenges%2F5")]
    [InlineData(false, "Student", "login?returnUrl=challenges%2F5", "challenges/5")]
    [InlineData(false, "Student", "login", "dashboard")]
    [InlineData(true, "Evaluator", "login", "evaluator")]
    public void The_first_sign_in_of_a_student_leads_to_the_setup(bool first, string role, string from, string to)
    {
        using var rig = new FormRig(LanguageState.English);
        rig.Api.On("api/auth/login", _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(new TokenResponse("access", DateTime.UtcNow.AddMinutes(15), "refresh", DateTime.UtcNow.AddDays(7), Samples.Me, role, first))))
            .On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(new MeResponse(Samples.Me, role, "Sara Ahmad", null, false))));
        rig.Nav.NavigateTo(from);
        var page = rig.Render<Login>();
        page.Find("input[type=email]").Change(Samples.Me);
        page.Find("input[type=password]").Change("Test-Passw0rd!");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Equal(to, rig.Nav.ToBaseRelativePath(rig.Nav.Uri)));
    }
}
