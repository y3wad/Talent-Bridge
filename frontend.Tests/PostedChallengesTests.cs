using System.Net;
using System.Text.Json;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Components.Pages.University;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>An organization posts challenges, changes them and reads the solutions (UC7, UC8, UC18, D114).</summary>
public class PostedChallengesTests
{
    private const string All = "api/challenges", Skills = "api/skills", Universities = "api/universities";
    private static readonly string One = $"api/challenges/{Samples.ChallengeId}", Solutions = $"{One}/submissions";

    private static readonly string Description = string.Join(' ', Enumerable.Repeat("pump", 40)), Goals = string.Join(' ', Enumerable.Repeat("reach", 15));

    private static RepresentativeRig Company(string language = LanguageState.English) => Signed(new("rep@company.example", 9, language), OrganizationTypes.Company);
    private static RepresentativeRig University(bool lead = false, string language = LanguageState.English) =>
        Signed(new(lead ? "lead@uni.example" : "eng@uni.example", 1, language), OrganizationTypes.University, lead);

    private static RepresentativeRig Signed(RepresentativeRig rig, string type, bool lead = false)
    {
        var session = rig.Rig.Client.Session;
        session.SetAccount(session.Account! with { OrganizationType = type, IsLead = lead });
        return rig.Answer(Universities, new[] { new UniversityOption(1, rig.Sample.University.Name, true, "uni.example"), new UniversityOption(2, "Other University", false, null) })
            .Answer("api/universities/1/colleges", new[] { new CollegeOption(11, rig.Sample.Engineering.Name, []), new CollegeOption(12, rig.Sample.Science.Name, []) })
            .Answer(Skills, new[] { new NamedOption(1, "Python"), new NamedOption(2, "Pumps") })
            .Answer(All, rig.Sample.Challenge).Answer(Solutions, Array.Empty<object>());
    }

    // ---------- the form ----------

    private static IRenderedComponent<T> Filled<T>(RepresentativeRig rig) where T : IComponent
    {
        var page = rig.Open<T>();
        page.Find("#c-title").Change("Predict pump failures");
        page.Find("#c-description").Change(Description);
        page.Find("#c-goals").Change(Goals);
        Fill(page, "c-objectives", "Warn one day before a failure", "Show the warnings on one page");
        Fill(page, "c-deliverables", "A working prototype");
        Fill(page, "c-criteria", "Accuracy", "Ease of use");
        Pick(page, "c-skill", "pyt", "Python");
        page.Find("#c-deadline").Change("2027-01-31T23:30:00");
        return page;
    }

    private static void Fill<T>(IRenderedComponent<T> page, string list, params string[] texts) where T : IComponent
    {
        for (var i = 0; i < texts.Length; i++)
            page.FindAll($"input[id^={list}-]")[i].Change(texts[i]);
    }

    private static void Pick<T>(IRenderedComponent<T> page, string field, string typed, string name) where T : IComponent
    {
        page.Find($"#{field}").Focus();
        page.Find($"#{field}").Input(typed);
        page.PressLine(text => text == name);
    }

    private static string[] SentList(RepresentativeRig rig, string path, string field) => JsonSerializer.Deserialize<string[]>(rig.Sent(path, field)!)!;

    [Fact]
    public void A_company_posts_a_challenge_and_its_page_opens()
    {
        using var rig = Company();
        var page = Filled<CompanyNewChallenge>(rig);
        Pick(page, "c-skill", "Water networks", "Add “Water networks”");
        page.Find("#c-difficulty").Change("Advanced");
        page.Find("#c-hours").Change("60");
        page.FindAll(".pair input")[0].Change("2");
        page.FindAll(".pair input")[1].Change("4");

        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Equal($"company/challenges/{Samples.ChallengeId}", rig.Address));
        Assert.Equal(["Predict pump failures", Description, Goals, "Public", "Advanced", "60", "2", "4"],
            new[] { "title", "description", "goals", "visibility", "difficulty", "estimatedHours", "minTeamSize", "maxTeamSize" }.Select(f => rig.Sent(All, f)));
        Assert.Equal(["Warn one day before a failure", "Show the warnings on one page"], SentList(rig, All, "objectives"));
        Assert.Equal(["A working prototype"], SentList(rig, All, "deliverables"));
        Assert.Equal(["Accuracy", "Ease of use"], SentList(rig, All, "evaluationCriteria"));
        Assert.Equal(["Python", "Water networks"], SentList(rig, All, "skills"));
        Assert.Equal(new DateTime(2027, 1, 31, 20, 30, 0, DateTimeKind.Utc), DateTime.Parse(rig.Sent(All, "deadline")!).ToUniversalTime()); // 23:30 in Amman
        Assert.Null(rig.Sent(All, "targetUniversityId"));
        Assert.Null(rig.Sent(All, "collegeId"));
    }

    [Fact]
    public void What_would_only_get_it_blocked_is_said_before_it_is_sent()
    {
        using var rig = Company();
        var page = rig.Open<CompanyNewChallenge>();
        Assert.False(page.Has(".field-problem"));
        page.Find("#c-title").Change("Pumps");
        page.Find("#c-description").Change("Too short");
        page.Find("#c-goals").Change(Goals);
        Fill(page, "c-objectives", "Warn one day before a failure", "Too short");
        page.Find("#c-deadline").Change("2026-12-26T12:00:00"); // an hour ago in Amman
        page.FindAll(".pair input")[0].Change("5");
        page.FindAll(".pair input")[1].Change("3");

        page.Find("form.challenge-form").Submit();

        Assert.Equal(
        [
            "2 of at least 40 words.", "Objective 2 has fewer than 5 words.", "Write at least one.", "Write at least 2.", "Add at least one skill.",
            "Choose a time in the future.", "The maximum is below the minimum.",
        ], page.FindAll(".field-problem").Select(p => Shown.Words(p.TextContent)));
        Assert.Contains(rig.Rig.JSInterop.Invocations, i => i.Identifier == "tb.focusProblem");
        Assert.Empty(rig.Calls(All));

        page.Find("#c-description").Change(Description); // each message goes when its field is right
        Assert.DoesNotContain("at least 40 words.", page.Text(".field-problem"));
    }

    [Fact]
    public void Lines_are_added_and_removed_and_empty_ones_are_not_sent()
    {
        using var rig = Company();
        var page = Filled<CompanyNewChallenge>(rig);
        Add("Add an objective", "c-objectives", 3);
        Add("Add an objective", "c-objectives", 4);
        Fill(page, "c-objectives", "Warn one day before a failure", "Remove this line before you send", "  ", "Show the warnings on one page ");
        page.Button("Remove Objective 2").Click();
        for (var lines = 2; lines <= 10; lines++)
            Add("Add another item", "c-deliverables", lines);
        Assert.False(page.HasButton("Add another item")); // ten is the most

        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Single(rig.Calls(All)));
        Assert.Equal(["Warn one day before a failure", "Show the warnings on one page"], SentList(rig, All, "objectives"));
        Assert.Equal(["A working prototype"], SentList(rig, All, "deliverables"));

        void Add(string button, string list, int lines)
        {
            page.Button(button).Click();
            page.WaitForAssertion(() => Assert.Equal(lines, page.FindAll($"input[id^={list}-]").Count)); // the search for the skill may still draw
        }
    }

    [Fact]
    public void A_skill_is_picked_once_and_can_be_removed()
    {
        using var rig = Company();
        var page = Filled<CompanyNewChallenge>(rig);
        page.Find("#c-skill").Input("pyth");
        page.WaitForAssertion(() => Assert.Equal(["Pumps", "Add “pyth”"], page.FindAll(".search-list li").Select(li => Shown.Words(li.TextContent)))); // Python is picked
        Pick(page, "c-skill", "PYTHON", "Add “PYTHON”");
        Assert.Equal(["Python"], page.FindAll(".picked-skills li").Select(li => Shown.Words(li.TextContent)));

        page.Button("Remove Python").Click();

        Assert.False(page.Has(".picked-skills"));
        page.Find("#c-skill").Input("typed but not taken");
        page.Find("#c-skill").Blur();
        page.Find("form.challenge-form").Submit();
        Assert.Empty(rig.Calls(All));
    }

    [Fact]
    public void A_company_may_choose_one_partner_university()
    {
        using var rig = Company();
        var page = Filled<CompanyNewChallenge>(rig);
        page.Find("input[value=university]").Change(true);
        page.Find("form.challenge-form").Submit();
        Assert.Empty(rig.Calls(All)); // which one?

        page.Find("#c-university").Focus();
        page.WaitForAssertion(() => Assert.Equal(["Example University"], page.FindAll("#c-university-list li, .search-list li").Select(li => Shown.Words(li.TextContent)).Distinct())); // partners only
        Pick(page, "c-university", "exam", "Example University");
        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("1", rig.Sent(All, "targetUniversityId")));
        Assert.Equal("University", rig.Sent(All, "visibility"));
    }

    [Fact]
    public void The_lead_of_a_university_chooses_the_college()
    {
        using var rig = University(lead: true);
        var page = Filled<UniversityNewChallenge>(rig);
        page.WaitForAssertion(() => Assert.Equal(["Choose...", "Engineering", "Science"], page.FindAll("#c-college option").Select(o => o.TextContent)));
        page.Find("#c-college").Change("12");
        page.Find("input[value=university]").Change(true);
        Assert.False(page.Has("#c-university")); // it is their own

        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Equal($"university/challenges/{Samples.ChallengeId}", rig.Address));
        Assert.Equal(("12", "University", null), (rig.Sent(All, "collegeId"), rig.Sent(All, "visibility"), rig.Sent(All, "targetUniversityId")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_colleges_representative_posts_for_that_college_and_only_a_partner_for_its_own_students(bool partner)
    {
        using var rig = University();
        rig.Answer(Universities, new[] { new UniversityOption(1, "Example University", partner, partner ? "uni.example" : null) });

        var page = rig.Open<UniversityNewChallenge>();

        page.WaitForAssertion(() => Assert.Equal(partner, page.Has("input[value=university]")));
        Assert.False(page.Has("#c-college"));
        Assert.Empty(rig.Calls("api/universities/1/colleges"));
    }

    [Fact]
    public void A_refusal_of_the_api_is_shown_and_the_text_stays()
    {
        using var rig = Company(LanguageState.Arabic);
        rig.Refuse(All, HttpStatusCode.BadRequest, "The deadline must be in the future.");
        var page = Filled<CompanyNewChallenge>(rig);

        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("اختر موعداً لم يمضِ.", page.Text(".api-problem")));
        Assert.Equal(Description, page.Find("#c-description").GetAttribute("value") ?? page.Find("#c-description").TextContent);
        Assert.Equal("company/new-challenge", rig.Address is "" ? "company/new-challenge" : rig.Address);
    }

    // ---------- one challenge ----------

    private static ChallengeResponse Managed(RepresentativeRig rig, ChallengeStatus status = ChallengeStatus.Open) =>
        rig.Sample.Challenge with { Status = status, Moderation = new(0.82, null, Samples.Now.AddDays(-1), null, null, null) };

    private static IRenderedComponent<CompanyChallenge> Open(RepresentativeRig rig, ChallengeResponse challenge, params SubmissionResponse[] solutions)
    {
        var page = rig.Answer(One, challenge).Answer(Solutions, solutions).Open<CompanyChallenge>(Samples.ChallengeId);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        return page;
    }

    [Theory]
    [InlineData(ChallengeStatus.Open, 5, "students see it, form teams", true)]
    [InlineData(ChallengeStatus.Open, -1, "The evaluators now score the solutions", true)]
    [InlineData(ChallengeStatus.PendingReview, 5, "a person at TalentBridge will review", true)]
    [InlineData(ChallengeStatus.Blocked, 5, "Students do not see this challenge", true)]
    [InlineData(ChallengeStatus.Closed, -1, "This challenge has ended", false)]
    [InlineData(ChallengeStatus.Archived, -1, "This challenge has ended", false)]
    [InlineData(ChallengeStatus.PendingUniversity, 5, "now waits for the university to accept it", true)]
    [InlineData(ChallengeStatus.PendingUniversity, -1, "Edit the challenge and set a new deadline", true)]
    [InlineData(ChallengeStatus.DeclinedByUniversity, 5, "The university declined this challenge", true)]
    [InlineData(ChallengeStatus.Withdrawn, 5, "This challenge was withdrawn", false)]
    public void The_page_says_where_the_challenge_stands(ChallengeStatus status, int days, string said, bool canChange)
    {
        using var rig = Company();
        var page = Open(rig, Managed(rig, status) with { Deadline = Samples.Now.AddDays(days) });

        Assert.Contains(said, page.Text(".notice"));
        Assert.Equal(canChange, page.HasButton("Edit the challenge"));
        Assert.Contains("82% Quality score", page.Text("aside"));
    }

    [Theory]
    [InlineData(LanguageState.English, "At least 2 objectives", "For platform admins only")]
    [InlineData(LanguageState.Arabic, "عدد الأهداف أقل من", "للإدارة فقط")]
    public void A_blocked_challenge_says_why_without_the_notes_for_admins(string language, string reason, string admins)
    {
        using var rig = Company(language);
        var page = Open(rig, rig.Sample.Blocked);

        Assert.Contains(reason, page.Text(".notice .reasons"));
        Assert.DoesNotContain(admins, page.Text("body, main"));
    }

    /// <summary>The API keeps the last reasons when the text is changed while the AI is down, and when an Admin opens the challenge.</summary>
    [Theory]
    [InlineData(ChallengeStatus.Open, false, "Notes", "Notes")]
    [InlineData(ChallengeStatus.Open, true, null, "Notes from an earlier check")]
    [InlineData(ChallengeStatus.PendingReview, false, null, "Notes from an earlier check")]
    [InlineData(ChallengeStatus.Blocked, false, null, "Notes")] // the notice at the top has them
    public void Reasons_about_an_earlier_text_are_only_for_the_admins(ChallengeStatus status, bool openedByAdmin, string? forTheCompany, string forAdmins)
    {
        using var rig = Company();
        var challenge = rig.Sample.Challenge with
        {
            Status = status,
            Moderation = new(0.82, "At least 2 objectives", Samples.Now.AddDays(-2), openedByAdmin ? 1 : null, openedByAdmin ? Samples.Now.AddDays(-1) : null, null),
        };

        Assert.Equal(forTheCompany, Heading(admins: false));
        Assert.Equal(forAdmins, Heading(admins: true));

        string? Heading(bool admins) =>
            rig.Rig.Render<CheckResult>(p => p.Add(c => c.Challenge, challenge).Add(c => c.ForAdmins, admins)).FindAll("h3").SingleOrDefault()?.TextContent;
    }

    [Fact]
    public void A_blocked_challenge_is_changed_and_opens()
    {
        using var rig = Company();
        var old = rig.Sample.Blocked with { Deadline = new DateTime(2027, 1, 5, 20, 59, 59, DateTimeKind.Utc), Description = Description, Goals = Goals, Objectives = ["Warn one day before a failure"] };
        var page = Open(rig, old);
        page.Button("Edit the challenge").Click();
        Assert.Equal(("Predict pump failures", "Python"), (page.Find("#c-title").GetAttribute("value"), page.Text(".picked-skills")));
        Assert.Equal(2, page.FindAll("input[id^=c-objectives-]").Count); // room for the one that is missing
        Fill(page, "c-objectives", "Warn one day before a failure", "Show the warnings on one page");
        rig.Answer(One, Managed(rig));

        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("The challenge is open", page.Text(".notice")));
        var call = Assert.Single(rig.Calls(One), c => c.Method == HttpMethod.Put);
        Assert.Equal(old.Deadline, JsonDocument.Parse(call.Body).RootElement.GetProperty("deadline").GetDateTime()); // to the second
        Assert.Contains(rig.Rig.JSInterop.Invocations, i => i.Identifier == "tb.showResult");
    }

    [Fact]
    public void A_challenge_can_be_changed_after_its_deadline_without_a_new_one()
    {
        using var rig = Company();
        var page = Open(rig, Managed(rig) with { Deadline = Samples.Now.AddDays(-2), Description = Description, Goals = Goals, Objectives = ["Warn one day before a failure", "Show the warnings on one page"] });
        page.Button("Edit the challenge").Click();
        page.Find("#c-title").Change("A better title");

        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Single(rig.Calls(One), c => c.Method == HttpMethod.Put));
        Assert.Equal("A better title", rig.Sent(One, "title"));
    }

    [Fact]
    public void Cancelling_a_change_brings_the_page_back()
    {
        using var rig = Company();
        var page = Open(rig, Managed(rig));
        page.Button("Edit the challenge").Click();
        page.Find("#c-title").Change("Something else");

        page.Button("Cancel").Click();

        Assert.False(page.Has("form.challenge-form"));
        Assert.Contains("Predict pump failures", page.Text(".review-head"));
        Assert.DoesNotContain(rig.Calls(One), c => c.Method == HttpMethod.Put);
    }

    /// <summary>Another college's challenge: the API shows no result of the check, and refuses its solutions (D64).</summary>
    [Fact]
    public void A_challenge_that_others_manage_is_only_read()
    {
        using var rig = University();
        var page = rig.Answer(One, rig.Sample.Challenge with { College = rig.Sample.Science }).Open<UniversityChallenge>(Samples.ChallengeId);

        page.WaitForAssertion(() => Assert.Contains("You can only view this challenge.", page.Text(".notice")));
        Assert.False(page.HasButton("Edit the challenge"));
        Assert.False(page.Has(".solutions"));
        Assert.Empty(rig.Calls(Solutions));
    }

    [Fact]
    public void The_solutions_come_with_the_winner_first_and_then_the_best_scores()
    {
        using var rig = Company();
        SubmissionResponse Team(int id, string name, SubmissionStatus status, double? score) =>
            rig.Sample.Solution with { Id = id, Team = rig.Sample.Solution.Team with { Name = name }, Status = status, Review = new(score is null ? 0 : 2, score) };

        var page = Open(rig, Managed(rig, ChallengeStatus.Closed), Team(1, "New", SubmissionStatus.Rejected, null), Team(2, "Good", SubmissionStatus.NotSelected, 91),
            Team(3, "Best", SubmissionStatus.Winner, 88.5), Team(4, "Fair", SubmissionStatus.NotSelected, 60));

        page.WaitForAssertion(() => Assert.Equal(["Best", "Good", "Fair", "New"], page.FindAll(".solutions .person-who a").Select(a => Shown.Words(a.TextContent))));
        Assert.Equal(["Score 88.5/100", "Winner", "Score 91/100"], page.FindAll(".solutions .stage").Take(3).Select(s => Shown.Words(s.TextContent)));
        Assert.Contains("the winner has been chosen", page.Text(".notice"));
        Assert.Equal("company/solutions/3", page.Find(".solutions .person-who a").GetAttribute("href"));
    }

    [Theory]
    [InlineData(5, "No solutions yet.")]
    [InlineData(-1, "The challenge ended without any solutions.")]
    public void A_challenge_without_solutions_says_so(int days, string said)
    {
        using var rig = Company();
        var page = Open(rig, Managed(rig) with { Deadline = Samples.Now.AddDays(days) });

        page.WaitForAssertion(() => Assert.Contains(said, page.Text(".solutions")));
    }

    // ---------- the list ----------

    [Fact]
    public void The_list_shows_the_own_challenges_and_an_empty_one_leads_to_the_form()
    {
        using var rig = Company();
        rig.Answer(All, Samples.Page(rig.Sample.Blocked));
        var page = rig.OpenAt<CompanyChallenges>("company/challenges");
        page.WaitForAssertion(() => Assert.Contains("Predict pump failures", page.Text(".row-card")));
        Assert.Equal("?mine=true&page=1&pageSize=20", Assert.Single(rig.Calls(All)).Query);
        Assert.Equal($"company/challenges/{Samples.ChallengeId}", page.Find(".row-card h2 a").GetAttribute("href"));
        Assert.Equal(["All", "Open", "Waiting for the university", "Declined", "Blocked", "Waiting for review", "Closed"], page.FindAll(".pill-tabs a").Select(a => Shown.Words(a.TextContent)));

        rig.Answer(All, Samples.Page());
        rig.Nav.NavigateTo("company/challenges?search=x");
        page.WaitForAssertion(() => Assert.Contains("Nothing matches this search", page.Text(".empty-box")));
        rig.Nav.NavigateTo("company/challenges");
        page.WaitForAssertion(() => Assert.Contains("You have not posted a challenge yet", page.Text(".empty-box")));
        Assert.Equal("company/new-challenge", page.Find(".empty-box a").GetAttribute("href"));
    }

    [Theory]
    [InlineData(typeof(CompanyLayout), "company/challenges?search=pump")]
    [InlineData(typeof(UniversityLayout), "university/challenges?search=pump")]
    public void The_search_at_the_top_searches_them(Type layout, string address)
    {
        using var rig = layout == typeof(CompanyLayout) ? Company() : University();
        var page = rig.Rig.Render<DynamicComponent>(p => p.Add(c => c.Type, layout));
        page.Find(".topbar-search input").Change(" pump ");

        page.Find(".topbar-search").Submit();

        Assert.Equal(address, rig.Address);
    }

    [Fact]
    public void The_list_names_the_university_and_says_why_it_declined()
    {
        using var rig = Company();
        rig.Answer(All, Samples.Page(rig.Sample.Together(CollaborationStatus.Accepted) with { Id = Guid.NewGuid() }, rig.Sample.Together(CollaborationStatus.Declined)));
        var page = rig.OpenAt<CompanyChallenges>("company/challenges?show=declined");

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".row-card").Count));
        Assert.Equal("?mine=true&status=DeclinedByUniversity&page=1&pageSize=20", Assert.Single(rig.Calls(All)).Query);
        var rows = page.FindAll(".row-card").Select(r => Shown.Words(r.TextContent)).ToList();
        Assert.Contains("In collaboration with Example University", rows[0]);
        Assert.Contains("For students of Example University", rows[1]);
        Assert.Contains("It falls into our exam weeks", rows[1]);

        rig.Nav.NavigateTo("company/challenges?show=university");
        page.WaitForAssertion(() => Assert.Contains("status=PendingUniversity", rig.Calls(All)[^1].Query));

        using var university = University().Answer(All, Samples.Page()); // its own challenges need no answer
        var own = university.OpenAt<UniversityChallenges>("university/challenges");
        Assert.DoesNotContain(own.FindAll(".pill-tabs a"), a => a.TextContent.Contains("university"));
    }

    // ---------- a company's challenge together with a university (D135) ----------

    [Fact]
    public void A_company_reads_why_the_university_declined_and_sends_it_a_changed_challenge()
    {
        using var rig = Company();
        var declined = rig.Sample.Together(CollaborationStatus.Declined) with { Description = Description, Goals = Goals, Objectives = ["Warn one day before a failure", "Show the warnings on one page"] };
        var page = Open(rig, declined);
        Assert.Contains("It falls into our exam weeks", page.Text(".notice"));
        Assert.Contains("For students of Example University", page.Text(".review-head"));
        Assert.DoesNotContain("In collaboration with", page.Text());
        Assert.Contains("CollaborationDeclined", page.Text("aside")); // the name and the value of a fact

        page.Button("Edit the challenge").Click();
        Assert.Contains("Edit and save it, and the university gets a new request.", page.Text("form .hint"));
        page.Find("#c-title").Change("After the exams");
        rig.Answer(One, rig.Sample.Together(CollaborationStatus.Pending));
        page.Find("form.challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("now waits for the university to accept it", page.Text(".notice")));
        Assert.Equal(("1", "University", "After the exams"), (rig.Sent(One, "targetUniversityId"), rig.Sent(One, "visibility"), rig.Sent(One, "title")));
    }

    [Theory]
    [InlineData(CollaborationStatus.Pending, "This withdraws the request to Example University. We tell that university.")]
    [InlineData(CollaborationStatus.Accepted, "This ends the collaboration with Example University. We tell that university.")]
    [InlineData(CollaborationStatus.Declined, null)] // nothing is left to end
    public void Opening_it_to_every_university_says_what_it_ends(CollaborationStatus answer, string? said)
    {
        using var rig = Company();
        var page = Open(rig, rig.Sample.Together(answer) with { Description = Description, Goals = Goals, Objectives = ["Warn one day before a failure", "Show the warnings on one page"] });
        page.Button("Edit the challenge").Click();
        Assert.False(page.Has(".notice.warn"));

        page.Find("input[value=public]").Change(true);

        Assert.Equal(said, page.Has(".notice.warn") ? page.Text(".notice.warn") : null);
        page.Find("form.challenge-form").Submit();
        page.WaitForAssertion(() => Assert.Equal("Public", rig.Sent(One, "visibility")));
        Assert.Null(rig.Sent(One, "targetUniversityId"));
    }

    [Fact]
    public void Another_university_is_asked_only_with_a_deadline_to_come()
    {
        using var rig = Company();
        rig.Answer(Universities, new[] { new UniversityOption(1, "Example University", true, "uni.example"), new UniversityOption(3, "Third University", true, "third.example") });
        var page = Open(rig, rig.Sample.Together(CollaborationStatus.Pending) with
        {
            Deadline = Samples.Now.AddDays(-1), Description = Description, Goals = Goals, Objectives = ["Warn one day before a failure", "Show the warnings on one page"],
        });
        page.Button("Edit the challenge").Click();
        Pick(page, "c-university", "third", "Third University");
        page.WaitForAssertion(() => Assert.Contains("This withdraws the request to Example University", page.Text(".notice.warn")));
        Assert.Contains("It gets a request after the check", page.Text("form .hint"));

        page.Find("form.challenge-form").Submit();
        Assert.Equal(["Choose a time in the future."], page.FindAll(".field-problem").Select(p => Shown.Words(p.TextContent)));
        Assert.DoesNotContain(rig.Calls(One), c => c.Method == HttpMethod.Put);

        page.Find("#c-deadline").Change("2027-01-31T23:30:00");
        page.Find("form.challenge-form").Submit();
        page.WaitForAssertion(() => Assert.Equal("3", rig.Sent(One, "targetUniversityId")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Who_it_is_for_is_fixed_from_the_first_team_on(bool together)
    {
        using var rig = Company();
        var page = Open(rig, (together ? rig.Sample.Together(CollaborationStatus.Accepted) : Managed(rig)) with
        {
            HasTeams = true, Description = Description, Goals = Goals, Objectives = ["Warn one day before a failure", "Show the warnings on one page"],
        });

        page.Button("Edit the challenge").Click();

        Assert.False(page.Has("input[value=public]"));
        Assert.False(page.Has("#c-university"));
        Assert.Contains("A team has formed for this challenge, so this can no longer be changed.", page.Text("form"));
        page.Find("form.challenge-form").Submit(); // the rest can still be changed
        page.WaitForAssertion(() => Assert.Equal(together ? ("University", "1") : ("Public", null), (rig.Sent(One, "visibility"), rig.Sent(One, "targetUniversityId"))));
    }

    [Theory]
    [InlineData(CollaborationStatus.Pending)]
    [InlineData(CollaborationStatus.Declined)]
    public void A_challenge_that_never_opened_can_be_withdrawn(CollaborationStatus answer)
    {
        using var rig = Company();
        var challenge = rig.Sample.Together(answer);
        rig.Refuse($"{One}/withdraw", HttpStatusCode.Conflict, "This request has already been answered or taken back.");
        var page = Open(rig, challenge);
        Assert.False(page.HasButton("Close the challenge"));

        page.Button("Withdraw the challenge").Click();
        Assert.Empty(rig.Calls($"{One}/withdraw"));
        page.Button("Withdraw").Click();
        page.WaitForAssertion(() => Assert.Contains("This request has already been answered", page.Text("aside .api-problem")));

        rig.Answer($"{One}/withdraw", challenge with { Status = ChallengeStatus.Withdrawn, Collaboration = null });
        page.Button("Withdraw the challenge").Click();
        page.Button("Withdraw").Click();
        page.WaitForAssertion(() => Assert.Contains("This challenge was withdrawn.", page.Text(".notice")));
        Assert.False(page.HasButton("Withdraw the challenge"));
        Assert.False(page.HasButton("Edit the challenge"));
    }

    /// <summary>It was open before universities were asked: it stays open, and is no collaboration.</summary>
    [Fact]
    public void An_older_challenge_for_one_university_stays_as_it_was()
    {
        using var rig = Company();
        var page = Open(rig, rig.Sample.Together(CollaborationStatus.Accepted) with { Collaboration = null });
        Assert.Contains("For students of Example University", page.Text(".review-head"));
        Assert.DoesNotContain("ollaboration", page.Text());
        Assert.False(page.HasButton("Withdraw the challenge"));

        page.Button("Edit the challenge").Click();
        Assert.Contains("stays open when you edit it", page.Text("form .hint"));
        Assert.DoesNotContain("the university gets a request", page.Text(".form-end"));
    }

    // ---------- one solution ----------

    private static IRenderedComponent<CompanySolution> OpenSolution(RepresentativeRig rig, SubmissionResponse solution, params EvaluationResponse[] evaluations)
    {
        var page = rig.Answer("api/submissions/70", solution).Answer("api/submissions/70/evaluations", evaluations).Open<CompanySolution>(70);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        return page;
    }

    [Fact]
    public void A_solution_shows_its_scores_the_team_and_the_reward()
    {
        using var rig = Company();
        EvaluationResponse By(int id, string name, int score) => new(id, 70, new EvaluatorRef(id, name), score, $"Good, says {name}", "Shorter text", Samples.Now, null);

        var page = OpenSolution(rig, rig.Sample.Solution with { Status = SubmissionStatus.Winner, Review = new(2, 85.5), Rewards = [new RewardResponse(1, RewardType.Cash, "First prize", 500)] },
            By(31, "Dana Faris", 90), By(32, "Omar Zaid", 81));

        var link = page.Find(".solution-link a");
        Assert.Equal(("https://code.example/pulse", "_blank", "noopener noreferrer"), (link.GetAttribute("href"), link.GetAttribute("target"), link.GetAttribute("rel")));
        Assert.Contains("Average 85.5/100", page.Text(".panel-head"));
        Assert.Equal(["90/100", "81/100"], page.FindAll(".evaluation .stage").Select(s => s.TextContent));
        Assert.Contains("Good, says Dana Faris", page.Text(".evaluation"));
        Assert.Equal(("Cash · 500", "First prize"), (page.Text(".rewards strong"), page.Text(".rewards small")));
        Assert.Contains("friend@uni.example", page.Text(".people"));
        Assert.Contains($"company/challenges/{Samples.ChallengeId}", page.FindAll(".crumbs a").Select(a => a.GetAttribute("href")));
    }

    [Theory]
    [InlineData(SubmissionStatus.Submitted, 5, "Scoring starts after the deadline.")]
    [InlineData(SubmissionStatus.UnderReview, -1, "Nobody has scored it yet.")]
    [InlineData(SubmissionStatus.Rejected, -1, "This solution was not scored.")]
    public void A_solution_without_scores_says_why(SubmissionStatus status, int days, string said)
    {
        using var rig = Company();
        var solution = rig.Sample.Solution;
        var page = OpenSolution(rig, solution with { Status = status, RejectionFeedback = "The link is empty", Challenge = solution.Challenge with { Deadline = Samples.Now.AddDays(days) } });

        page.WaitForAssertion(() => Assert.Contains(said, page.Text(".panel-empty")));
        Assert.Equal(status == SubmissionStatus.Rejected, page.Text().Contains("The link is empty"));
    }

    /// <summary>The text of a solution's page for one of the roles that see it. The solution has no score yet.</summary>
    private static string Unscored(string role, string language, ChallengeStatus status, int days)
    {
        string Read<TRig, TPage>(TRig rig) where TRig : SignedInRig<TRig> where TPage : IComponent
        {
            using (rig)
            {
                var solution = rig.Sample.Solution;
                var page = rig.Answer("api/submissions/70", solution with { Challenge = solution.Challenge with { Status = status, Deadline = Samples.Now.AddDays(days) } })
                    .Answer("api/submissions/70/evaluations", Array.Empty<EvaluationResponse>()).Open<TPage>(70);
                page.WaitForAssertion(() => Assert.True(page.Has(".panel-empty")));
                return page.Text();
            }
        }
        return role switch
        {
            "Company" => Read<RepresentativeRig, CompanySolution>(Company(language)),
            "University" => Read<RepresentativeRig, UniversitySolution>(University(language: language)),
            "Evaluator" => Read<EvaluatorRig, EvaluatorSolution>(new EvaluatorRig(language)),
            _ => Read<AdminRig, AdminSolution>(new AdminRig(language)),
        };
    }

    [Theory]
    [InlineData("Company", LanguageState.Arabic)]
    [InlineData("Company", LanguageState.English)]
    [InlineData("University", LanguageState.Arabic)]
    [InlineData("University", LanguageState.English)]
    [InlineData("Evaluator", LanguageState.Arabic)]
    [InlineData("Evaluator", LanguageState.English)]
    [InlineData("Admin", LanguageState.Arabic)]
    [InlineData("Admin", LanguageState.English)]
    public void Scoring_that_is_open_is_not_announced_for_later(string role, string language)
    {
        var (later, nobody) = language == LanguageState.English
            ? ("Scoring starts after the deadline", "Nobody has scored it yet.") : ("يبدأ التقييم بعد آخر موعد للتسليم", "لم يقيّمه أحد بعد.");

        // Closed five days before its deadline: scoring has started.
        var closedEarly = Unscored(role, language, ChallengeStatus.Closed, 5);
        Assert.Contains(nobody, closedEarly);
        Assert.DoesNotContain(later, closedEarly);

        var open = Unscored(role, language, ChallengeStatus.Open, 5);
        Assert.Contains(later, open);
        Assert.DoesNotContain(nobody, open);
        Assert.Contains(nobody, Unscored(role, language, ChallengeStatus.Open, -1));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    public void A_solution_of_somebody_elses_challenge_is_not_shown(HttpStatusCode status)
    {
        using var rig = Company();
        var page = rig.Refuse("api/submissions/70", status, "Submission not found.").Open<CompanySolution>(70);

        page.WaitForAssertion(() => Assert.Contains("This solution was not found", page.Text(".empty-box")));
    }

    // ---------- both languages, with data ----------

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_pages_is_in_the_other_language(string language)
    {
        using var rig = Company(language);
        var (sample, english) = (rig.Sample, language == LanguageState.English);
        var texts = new List<string>();
        void Read<T>(IRenderedComponent<T> page) where T : IComponent => texts.AddRange(PageRig.Texts(page.Markup));

        rig.Answer(All, Samples.Page(sample.Blocked with { College = sample.Engineering }, sample.Waiting));
        var list = rig.OpenAt<CompanyChallenges>("company/challenges");
        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll(".row-card").Count));
        Read(list);
        foreach (var status in Enum.GetValues<ChallengeStatus>())
        {
            var page = Open(rig, Managed(rig, status), sample.Solution with { Review = new(1, 70) });
            page.WaitForAssertion(() => Assert.True(page.Has(".person")));
            Read(page);
        }
        var blocked = Open(rig, sample.Blocked);
        Read(blocked);
        blocked.Button(sample.T("تعديل التحدي", "Edit the challenge")).Click();
        Read(blocked);
        blocked.Find("form.challenge-form").Submit();
        Read(blocked);
        foreach (var answer in Enum.GetValues<CollaborationStatus>())
        {
            var page = Open(rig, sample.Together(answer) with { HasTeams = answer == CollaborationStatus.Ended });
            Read(page);
            page.Button(sample.T("تعديل التحدي", "Edit the challenge")).Click();
            Read(page);
            if (answer == CollaborationStatus.Ended)
                continue; // it has a team
            page.Find("input[value=public]").Change(true);
            Read(page);
        }
        foreach (var status in Enum.GetValues<SubmissionStatus>())
            Read(OpenSolution(rig, sample.Solution with { Status = status, Review = new(2, 75), Rewards = [new RewardResponse(1, RewardType.Internship, sample.T("تدريب", "Training"), null)] },
                new EvaluationResponse(1, 70, new EvaluatorRef(31, sample.T("دانا فارس", "Dana Faris")), 75, sample.T("واضح", "Clear"), sample.T("اختصار", "Shorter"), Samples.Now, null)));

        var wrong = texts.Where(t => english ? RazorText.HasArabic(t) : t.Any(char.IsAsciiLetter) && !RazorText.HasArabic(t)
            && !t.Contains('@') && !t.StartsWith("https://") && !DateTime.TryParse(t, out _) && t is not ("Python" or "TalentBridge")).Distinct().ToList();
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }
}
