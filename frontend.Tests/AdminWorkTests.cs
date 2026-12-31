using System.Net;
using System.Text.Json;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>
/// Closing a challenge and choosing its fields, for those who posted it and for an Admin, and the rest of an Admin's work: changing
/// any challenge, rewards, organizations, a university's lead, the Admins, the fields and the AI's index (D118).
/// </summary>
public class AdminWorkTests
{
    private const string University = "api/organizations/1", Staff = "api/admin/staff", Fields = "api/categories", Sync = "api/ai/index-sync";
    private static readonly string One = $"api/challenges/{Samples.ChallengeId}";
    private static readonly string Solutions = $"{One}/submissions";
    private static readonly NamedOption[] Seven = [.. Enumerable.Range(1, 6).Select(i => new NamedOption(i, $"Field {i}")), new(15, "Marketing")];
    private static readonly ModerationInfo Checked = new(0.8, null, Samples.Now.AddDays(-2), null, null, null);

    private static RepresentativeRig Company() => new("rep@company.example", 9);

    private static IRenderedComponent<CompanyChallenge> Posted(RepresentativeRig rig, ChallengeResponse challenge) =>
        Ready(rig.Answer(One, challenge with { Moderation = Checked }).Answer(Solutions, Array.Empty<object>()).Answer(Fields, Seven).Open<CompanyChallenge>(Samples.ChallengeId));

    private static IRenderedComponent<AdminChallenge> Any(AdminRig rig, ChallengeResponse challenge) =>
        Ready(rig.Answer(One, challenge with { Moderation = Checked }).Answer(Solutions, new[] { rig.Sample.Solution }).Answer(Fields, Seven).Open<AdminChallenge>(Samples.ChallengeId));

    private static IRenderedComponent<T> Ready<T>(IRenderedComponent<T> page) where T : IComponent
    {
        page.WaitForAssertion(() => Assert.True(page.Has(".facts")));
        return page;
    }

    // ---------- closing ----------

    [Fact]
    public void Closing_asks_first_and_then_reads_the_solutions_again()
    {
        using var rig = Company();
        var page = Posted(rig, rig.Sample.Challenge);
        rig.On($"{One}/close", _ =>
        {
            rig.Answer(Solutions, new[] { rig.Sample.Solution });
            return FakeApi.Json(HttpStatusCode.OK, Samples.Json(rig.Sample.Challenge with { Status = ChallengeStatus.Closed, Moderation = Checked }));
        });

        page.Button("Close the challenge").Click();
        Assert.Empty(rig.Calls($"{One}/close"));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("The challenge is closed, and no new solutions can be submitted", page.Text()));
        Assert.Contains("The Pulse", page.Text(".solutions"));
        Assert.False(page.HasButton("Close the challenge"));
        Assert.False(page.HasButton("Edit the challenge"));
        Assert.False(page.HasButton("Change the fields"));
    }

    /// <summary>A blocked challenge that is closed would be shown to other organizations, so it is not offered.</summary>
    [Theory]
    [InlineData(ChallengeStatus.Open, true)]
    [InlineData(ChallengeStatus.Blocked, false)]
    [InlineData(ChallengeStatus.PendingReview, false)]
    [InlineData(ChallengeStatus.Closed, false)]
    [InlineData(ChallengeStatus.Archived, false)]
    public void Only_an_open_challenge_can_be_closed(ChallengeStatus status, bool offered)
    {
        using var rig = Company();
        using var admin = new AdminRig();

        Assert.Equal(offered, Posted(rig, rig.Sample.Challenge with { Status = status }).HasButton("Close the challenge"));
        Assert.Equal(offered, Any(admin, admin.Sample.Challenge with { Status = status }).HasButton("Close the challenge"));
    }

    [Fact]
    public void A_refused_closing_says_why()
    {
        using var rig = Company();
        var page = Posted(rig, rig.Sample.Challenge with { Deadline = Samples.Now.AddDays(-1) });
        rig.Refuse($"{One}/close", HttpStatusCode.Conflict, "A closed or archived challenge cannot be changed.");
        Assert.Contains("Scoring and choosing a winner stay possible", page.Text());

        page.Button("Close the challenge").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("A closed or archived challenge cannot be changed.", page.Text()));
        Assert.True(page.HasButton("Close the challenge"));
    }

    // ---------- the fields ----------

    [Fact]
    public void The_fields_are_chosen_when_the_check_was_not_sure()
    {
        using var rig = Company();
        var page = Posted(rig, rig.Sample.Challenge with { Categories = [] });
        Assert.Contains("The check was not sure", page.Text(".notice.warn"));

        page.Button("Choose the field").Click();
        page.WaitForAssertion(() => Assert.True(page.Has("#f-add")));
        Assert.True(page.Button("Save").HasAttribute("disabled")); // at least one
        foreach (var id in new[] { "1", "2", "3", "4", "15" })
            page.Find("#f-add").Change(id);
        Assert.False(page.Has("#f-add")); // the most a challenge can have
        page.Find("[aria-label='Remove Field 2']").Click();
        Assert.Contains("Field 2", page.Find("#f-add").TextContent);
        Assert.DoesNotContain("Marketing", page.Find("#f-add").TextContent);
        rig.Answer($"{One}/categories", rig.Sample.Challenge with { Categories = [new(15, "Marketing", null)], Moderation = Checked });
        page.Find(".fields-form").Submit();

        page.WaitForAssertion(() => Assert.True(page.HasButton("Change the fields")));
        Assert.Equal("[1,3,4,15]", rig.Sent($"{One}/categories", "categoryIds"));
        Assert.Contains("Marketing", page.Text(".facts"));
        Assert.Empty(page.FindAll(".notice.warn"));
    }

    [Fact]
    public void Cancelling_keeps_the_fields()
    {
        using var rig = new AdminRig();
        var page = Any(rig, rig.Sample.Challenge);

        page.Button("Change the fields").Click();
        page.WaitForAssertion(() => Assert.True(page.Has(".fields-form")));
        page.Find(".skill-remove").Click();
        page.Button("Cancel").Click();

        Assert.Contains("Data Science and Artificial Intelligence", page.Text(".facts"));
        page.Button("Change the fields").Click();
        Assert.Single(page.FindAll(".fields-form .skill"));
        Assert.Single(rig.Calls(Fields)); // read once
    }

    // ---------- an Admin and any challenge ----------

    [Theory]
    [InlineData(ChallengeStatus.Closed, "the challenge stays closed", "The change is saved, and the challenge stays closed.")]
    [InlineData(ChallengeStatus.Blocked, "open to students at once", "The change is saved, and the challenge is open to students.")]
    public void An_admin_changes_any_challenge_without_the_check(ChallengeStatus status, string before, string after)
    {
        using var rig = new AdminRig();
        var words = string.Join(' ', Enumerable.Repeat("word", 45));
        var challenge = rig.Sample.Challenge with { Status = status, Description = words, Goals = words, Objectives = [words, words] };
        var page = Any(rig, challenge);

        page.Button("Edit").Click();
        page.WaitForAssertion(() => Assert.True(page.Has(".challenge-form")));
        Assert.Contains(before, page.Text(".form-end"));
        Assert.False(page.Has("#c-college")); // a company has none
        page.Find("#c-title").Change("A better title");
        var saved = challenge with { Title = "A better title", Status = status == ChallengeStatus.Closed ? status : ChallengeStatus.Open };
        rig.Answer(One, saved with { Moderation = Checked });
        page.Find(".challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Contains(after, page.Text(".notice")));
        Assert.Equal("A better title", rig.Sent(One, "title"));
        Assert.Contains("A better title", page.Text(".review-head"));
        Assert.False(page.Has(".challenge-form"));
    }

    [Fact]
    public void An_admin_can_move_a_universitys_challenge_to_another_college()
    {
        using var rig = new AdminRig();
        var words = string.Join(' ', Enumerable.Repeat("word", 45));
        var challenge = rig.Sample.Challenge with { PostedByOrganization = rig.Sample.University, College = rig.Sample.Engineering, Description = words, Goals = words, Objectives = [words, words] };
        rig.Answer("api/universities/1/colleges", rig.Sample.Colleges).Answer("api/universities", new[] { new { id = 1, name = "Example University", isPartner = true } });
        var page = Any(rig, challenge);

        page.Button("Edit").Click();
        page.WaitForAssertion(() => Assert.Equal("11", page.Find("#c-college").GetAttribute("value")));
        Assert.Contains("Only students of that university", page.Text(".challenge-form"));
        page.Find("#c-college").Change("12");
        page.Find(".challenge-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("12", rig.Sent(One, "collegeId")));
    }

    [Fact]
    public void An_admin_reads_the_solutions_of_any_challenge()
    {
        using var rig = new AdminRig();
        var page = Any(rig, rig.Sample.Challenge);

        page.WaitForAssertion(() => Assert.Equal($"admin/solutions/{rig.Sample.Solution.Id}", page.Find(".solutions a").GetAttribute("href")));
    }

    // ---------- rewards ----------

    private static IRenderedComponent<AdminSolution> Winner(AdminRig rig, out SubmissionResponse winner)
    {
        winner = rig.Sample.Solution with { Status = SubmissionStatus.Winner, Rewards = [new(7, RewardType.Cash, "For the team", 200m), new(8, RewardType.Certificate, "For each member", null)] };
        var page = rig.Answer($"api/submissions/{winner.Id}", winner).Answer($"api/submissions/{winner.Id}/evaluations", Array.Empty<object>()).Open<AdminSolution>(winner.Id);
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".rewards li").Count));
        return page;
    }

    [Fact]
    public void An_admin_changes_a_reward()
    {
        using var rig = new AdminRig();
        var page = Winner(rig, out var winner);
        Assert.Equal($"admin/challenges/{Samples.ChallengeId}", page.FindAll(".crumbs a")[1].GetAttribute("href"));

        page.Find(".rewards .mini-btn").Click();
        Assert.Equal(("Cash", "200"), (page.Find("#reward-7-type").GetAttribute("value"), page.Find("#reward-7-amount").GetAttribute("value")));
        page.Find("#reward-7-type").Change("Internship");
        page.Find("#reward-7-text").Change(" Three months ");
        rig.On("api/rewards/7", _ =>
        {
            rig.Answer($"api/submissions/{winner.Id}", winner with { Rewards = [new(7, RewardType.Internship, "Three months", null)] });
            return FakeApi.Json(HttpStatusCode.OK, Samples.Json(new RewardResponse(7, RewardType.Internship, "Three months", null)));
        });
        page.Find(".rewards form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Three months", page.Text(".rewards")));
        Assert.Equal(("Internship", "Three months", null), (rig.Sent("api/rewards/7", "type"), rig.Sent("api/rewards/7", "description"), rig.Sent("api/rewards/7", "amount")));
        Assert.False(page.Has(".rewards form"));
    }

    [Fact]
    public void An_admin_removes_even_the_last_reward()
    {
        using var rig = new AdminRig();
        var page = Winner(rig, out var winner);
        rig.On("api/rewards/7", _ =>
        {
            rig.Answer($"api/submissions/{winner.Id}", winner with { Rewards = [] });
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        page.Find(".rewards .mini-btn.danger").Click();
        Assert.Empty(rig.Calls("api/rewards/7"));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("This win has no rewards.", page.Text()));
        Assert.Equal(HttpMethod.Delete, Assert.Single(rig.Calls("api/rewards/7")).Method);
    }

    [Fact]
    public void A_reward_that_is_gone_is_said_and_the_list_is_read_again()
    {
        using var rig = new AdminRig(LanguageState.Arabic);
        var page = Winner(rig, out var winner);
        rig.On("api/rewards/7", _ =>
        {
            rig.Answer($"api/submissions/{winner.Id}", winner with { Rewards = [winner.Rewards[1]] });
            return FakeApi.Problem(HttpStatusCode.NotFound, "Reward not found.");
        });

        page.Find(".rewards .mini-btn.danger").Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Single(page.FindAll(".rewards li")));
        Assert.Contains("لم نجد هذه الجائزة", page.Text());
    }

    // ---------- an organization and its lead ----------

    private static IRenderedComponent<AdminOrganization> Organization(AdminRig rig, OrganizationDetailResponse details)
    {
        var page = rig.Answer(University, details).Answer("api/universities/1/colleges", rig.Sample.Colleges).Answer(Fields, Seven).Open<AdminOrganization>(1);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        return page;
    }

    [Fact]
    public void An_organization_is_changed()
    {
        using var rig = new AdminRig();
        var page = Organization(rig, rig.Sample.UniversityDetails);

        page.Button("Edit the details").Click();
        Assert.Equal(("Example University", "Irbid", "uni.example"), (page.Find("#o-name").GetAttribute("value"), page.Find("#o-city").GetAttribute("value"), page.Find("#o-domain").GetAttribute("value")));
        Assert.False(page.Has("input[name=o-type]")); // the kind stays
        page.Find("#o-city").Change("Amman");
        var saved = rig.Sample.UniversityDetails.Organization with { City = "Amman" };
        rig.On(University, request => FakeApi.Json(HttpStatusCode.OK, request.Method == HttpMethod.Put ? Samples.Json(saved) : Samples.Json(rig.Sample.UniversityDetails with { Organization = saved })));
        page.Find(".account-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("The details are saved.", page.Text()));
        Assert.Equal(("Amman", "True"), (rig.Sent(University, "city"), rig.Sent(University, "isPartner")));
        Assert.Contains("Amman", page.Text(".review-head"));
        Assert.False(page.Has("#o-name"));
    }

    private static OrganizationDetailResponse WithActiveRepresentative(AdminRig rig, bool withLead = true)
    {
        var details = rig.Sample.UniversityDetails;
        return details with { Representatives = [.. details.Representatives.Where(r => withLead || !r.IsLead).Select(r => r with { IsActive = true })] };
    }

    [Theory]
    [InlineData("12", "12", "False")]
    [InlineData("left", null, "True")]
    public void Another_lead_is_appointed_and_the_old_one_gets_a_place_or_leaves(string choice, string? college, string removed)
    {
        using var rig = new AdminRig();
        var page = Organization(rig, WithActiveRepresentative(rig));

        page.Button("Make lead representative").Click(); // only on the one who is not the lead
        Assert.Contains("And what happens to Nour Hasan", page.Text(".person-below"));
        page.Find(".person-below form").Submit();
        Assert.Empty(rig.Calls($"{University}/lead")); // nothing is chosen yet
        page.Find("#lead-23").Change(choice);
        rig.Answer($"{University}/lead", rig.Sample.UniversityDetails.Representatives[1] with { IsLead = true, College = null });
        page.Find(".person-below form").Submit();

        page.WaitForAssertion(() => Assert.False(page.Has(".person-below form")));
        Assert.Equal(("23", college, removed), (rig.Sent($"{University}/lead", "representativeId"), rig.Sent($"{University}/lead", "formerLeadCollegeId"), rig.Sent($"{University}/lead", "removeFormerLead")));
        Assert.Equal(2, rig.Calls(University).Count); // read again
    }

    [Fact]
    public void Without_a_lead_nobody_has_to_go()
    {
        using var rig = new AdminRig();
        var page = Organization(rig, WithActiveRepresentative(rig, withLead: false));
        rig.Refuse($"{University}/lead", HttpStatusCode.Conflict, "Another lead was appointed at the same time. Try again.");

        page.Button("Make lead representative").Click();
        Assert.False(page.Has("#lead-23"));
        page.Find(".person-below form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Another lead representative was appointed at the same time.", page.Text(".person-below")));
        Assert.Equal("False", rig.Sent($"{University}/lead", "removeFormerLead"));
    }

    [Fact]
    public void A_disabled_representative_cannot_become_the_lead()
    {
        using var rig = new AdminRig();

        Assert.False(Organization(rig, rig.Sample.UniversityDetails).HasButton("Make lead representative"));
    }

    // ---------- the Admins ----------

    private static StaffResponse[] Admins(AdminRig rig) =>
    [
        new(1, Samples.Admin, rig.Sample.T("هدى سالم", "Huda Salem"), rig.Sample.T("إدارة المنصة", "Platform"), true, Samples.Now.AddDays(-90)),
        new(2, "second@bridge.example", rig.Sample.T("عمر زيد", "Omar Zaid"), rig.Sample.T("الدعم", "Support"), true, Samples.Now.AddDays(-9)),
    ];

    [Fact]
    public void The_admins_are_listed_and_one_is_disabled_by_the_email()
    {
        using var rig = new AdminRig();
        var page = rig.Answer(Staff, Admins(rig)).OpenAt<AdminUsers>("admin/users?show=admins");
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".person").Count));
        var (own, other) = (page.FindAll(".person")[0], page.FindAll(".person")[1]);
        Assert.All(["Huda Salem", "Platform", "You"], text => Assert.Contains(text, own.TextContent));
        Assert.Equal(["Edit"], own.QuerySelectorAll("button").Select(b => Shown.Words(b.TextContent))); // nobody locks themselves out
        const string Disable = "api/admin/accounts/second%40bridge.example/disable";
        rig.Answer(Disable, new AccountStatusResponse("second@bridge.example", "Admin", false));

        other.QuerySelector(".mini-btn.danger")!.Click();
        page.Find(".person .confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Equal(2, rig.Calls(Staff).Count));
        Assert.Single(rig.Calls(Disable));
    }

    [Fact]
    public void A_name_and_a_job_title_are_changed_and_the_own_name_also_in_the_top_bar()
    {
        using var rig = new AdminRig();
        rig.Answer(Staff, Admins(rig));
        var page = rig.OpenAt<AdminUsers>("admin/users?show=admins");
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".person").Count));
        var other = Admins(rig)[1] with { Name = "Omar Z. Zaid", JobTitle = "Support lead" };
        rig.Answer($"{Staff}/2", other).Answer("api/auth/me", new { email = Samples.Admin, role = "Admin", name = "Huda S. Salem", isActive = true });

        page.FindAll(".person")[1].QuerySelector("button")!.Click();
        Assert.Equal(("Omar Zaid", "Support"), (page.Find("#admin-2-name").GetAttribute("value"), page.Find("#admin-2-job").GetAttribute("value")));
        page.Find("#admin-2-job").Change("");
        page.Find(".inline-form").Submit();
        Assert.Empty(rig.Calls($"{Staff}/2")); // both are needed
        page.Find("#admin-2-name").Change(other.Name);
        page.Find("#admin-2-job").Change(other.JobTitle);
        rig.Answer(Staff, new[] { Admins(rig)[0], other });
        page.Find(".inline-form").Submit();
        page.WaitForAssertion(() => Assert.Contains("Omar Z. Zaid", page.Text()));
        Assert.Equal((other.Name, other.JobTitle), (rig.Sent($"{Staff}/2", "name"), rig.Sent($"{Staff}/2", "jobTitle")));
        Assert.False(page.Has(".inline-form"));
        Assert.Empty(rig.Calls("api/auth/me")); // somebody else's name

        rig.Answer($"{Staff}/1", Admins(rig)[0] with { Name = "Huda S. Salem" });
        page.FindAll(".person")[0].QuerySelector("button")!.Click();
        page.Find("#admin-1-name").Change("Huda S. Salem");
        page.Find(".inline-form").Submit();
        page.WaitForAssertion(() => Assert.Equal("Huda S. Salem", rig.Rig.Client.Session.Account!.Name));
    }

    [Fact]
    public void A_refused_change_of_an_admin_says_why_and_keeps_what_was_typed()
    {
        using var rig = new AdminRig(LanguageState.Arabic);
        rig.Answer(Staff, Admins(rig)).Refuse($"{Staff}/2", HttpStatusCode.NotFound, "Admin not found.");
        var page = rig.OpenAt<AdminUsers>("admin/users?show=admins");
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".person").Count));

        page.FindAll(".person")[1].QuerySelector("button")!.Click();
        page.Find("#admin-2-name").Change("عمر زيدان");
        page.Find(".inline-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("لم نجد هذا المسؤول.", page.Text(".person-below")));
        Assert.Equal("عمر زيدان", page.Find("#admin-2-name").GetAttribute("value"));
        page.Button("إلغاء").Click();
        Assert.False(page.Has(".inline-form"));
    }

    [Fact]
    public void An_admin_is_added_with_a_job_title_and_the_first_password_is_shown_once()
    {
        using var rig = new AdminRig();
        var page = rig.Answer(Staff, Admins(rig)).OpenAt<AdminUsers>("admin/users?show=admins");
        page.WaitForAssertion(() => Assert.True(page.HasButton("Add a platform admin")));

        page.Button("Add a platform admin").Click();
        Assert.Contains("can do everything you can", page.Text(".notice.warn"));
        page.Find("#new-admin-name").Change("Rana Sami");
        page.Find("#new-admin-email").Change("rana@bridge.example");
        page.Find("#new-admin-job").Change("Support");
        var password = page.Find("#new-admin-password").GetAttribute("value")!;
        rig.On(Staff, request => request.Method == HttpMethod.Post
            ? FakeApi.Json(HttpStatusCode.Created, Samples.Json(new StaffResponse(3, "rana@bridge.example", "Rana Sami", "Support", true, Samples.Now)))
            : FakeApi.Json(HttpStatusCode.OK, Samples.Json(Admins(rig))));
        page.Find(".account-form").Submit();

        page.WaitForAssertion(() => Assert.Contains(password, page.Text(".added-account")));
        Assert.Equal(("Support", password), (rig.Sent(Staff, "jobTitle"), rig.Sent(Staff, "password")));
        page.Button("I've passed them on, hide them").Click();
        Assert.DoesNotContain(password, page.Markup);
    }

    // ---------- the fields and the AI ----------

    [Fact]
    public void The_fields_are_shown_by_their_arabic_names_with_the_stored_ones()
    {
        using var rig = new AdminRig(LanguageState.Arabic);
        var page = rig.Answer(Fields, new[] { new NamedOption(1, "Marketing"), new NamedOption(2, "Biology"), new NamedOption(3, "Robotics") }).Open<AdminFields>();

        page.WaitForAssertion(() => Assert.Equal(["الأحياء", "التسويق", "Robotics"], page.FindAll(".person strong").Select(s => s.TextContent).Order(StringComparer.Create(new("ar"), true)).ToArray()));
        Assert.Equal(["Biology", "Marketing"], page.FindAll(".person small").Select(s => s.TextContent).Order()); // Robotics is only typed
    }

    [Fact]
    public void A_field_is_added_and_renamed()
    {
        using var rig = new AdminRig();
        var page = rig.Answer(Fields, new[] { new NamedOption(1, "Marketing"), new NamedOption(3, "Robotics") }).Open<AdminFields>();
        page.WaitForAssertion(() => Assert.Contains("2 fields", page.Text(".found")));

        page.Button("Add a field").Click();
        page.Find("#field-new").Change(" Tourism ");
        rig.On(Fields, request => FakeApi.Json(request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK, request.Method == HttpMethod.Post
            ? Samples.Json(new NamedOption(4, "Tourism")) : Samples.Json(new[] { new NamedOption(1, "Marketing"), new NamedOption(3, "Robotics"), new NamedOption(4, "Tourism") })));
        page.Find(".inline-form").Submit();
        page.WaitForAssertion(() => Assert.Contains("Field added: Tourism", page.Text(".notice")));
        Assert.Equal("Tourism", rig.Sent(Fields, "name"));
        Assert.Contains("3 fields", page.Text(".found"));

        page.FindAll(".person")[0].QuerySelector("button")!.Click();
        Assert.Contains("already has an Arabic name", page.Text(".person-below"));
        page.Find("#field-1").Change("Robotics");
        rig.Refuse($"{Fields}/1", HttpStatusCode.Conflict, "A category with this name already exists.");
        page.Find(".inline-form").Submit();
        page.WaitForAssertion(() => Assert.Contains("A category with this name already exists.", page.Text(".person-below")));
        Assert.Equal("Robotics", page.Find("#field-1").GetAttribute("value")); // what was typed stays

        page.FindAll(".person")[1].QuerySelector("button")!.Click(); // another one: its own name, no old message
        Assert.Equal("Robotics", page.Find("#field-3").GetAttribute("value"));
        Assert.DoesNotContain("already exists", page.Text());
        Assert.DoesNotContain("Arabic name", page.Text(".person-below"));
    }

    [Theory]
    [InlineData(12, 0, 0, "Nothing was missing. 12 challenges compared.")]
    [InlineData(12, 3, 3, "3 challenges sent, of 3 that were missing.")]
    public void The_ai_gets_what_it_is_missing(int all, int missing, int sent, string said)
    {
        using var rig = new AdminRig();
        var page = rig.Answer(Fields, Seven).Answer(Sync, new AiIndexSyncReport(true, all, missing, sent)).Open<AdminFields>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Send what is missing")));

        page.Button("Send what is missing").Click();

        page.WaitForAssertion(() => Assert.Contains(said, page.Text(".notice")));
        Assert.Equal(HttpMethod.Post, Assert.Single(rig.Calls(Sync)).Method);
    }

    [Fact]
    public void An_ai_that_does_not_answer_is_said()
    {
        using var rig = new AdminRig();
        rig.Answer(Fields, Seven).On(Sync, _ => FakeApi.Json(HttpStatusCode.ServiceUnavailable, Samples.Json(new AiIndexSyncReport(false, 12, 0, 0))));
        var page = rig.Open<AdminFields>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Send what is missing")));

        page.Button("Send what is missing").Click();

        page.WaitForAssertion(() => Assert.Contains("The AI is not responding right now", page.Text("[role=alert]")));
        Assert.False(page.Has("[role=status]"));
        Assert.True(page.HasButton("Send what is missing"));
    }

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_pages_is_in_the_other_language(string language)
    {
        using var rig = new AdminRig(language);
        rig.Answer(Staff, Admins(rig)).Answer(Sync, new AiIndexSyncReport(true, 3, 2, 1));
        var texts = new List<string>();

        var fields = rig.Answer(Fields, new[] { new NamedOption(1, "Marketing") }).Open<AdminFields>();
        fields.WaitForAssertion(() => Assert.True(fields.Has(".person")));
        fields.Find(".person button").Click();
        fields.FindAll(".panel").Last().QuerySelector("button")!.Click();
        fields.WaitForAssertion(() => Assert.True(fields.Has(".notice")));
        texts.AddRange(PageRig.Texts(fields.Markup).Where(t => t != "Marketing"));

        var admins = rig.OpenAt<AdminUsers>("admin/users?show=admins");
        admins.WaitForAssertion(() => Assert.True(admins.Has(".person")));
        admins.Find(".panel-head button").Click();
        var password = admins.Find("#new-admin-password").GetAttribute("value");
        admins.FindAll(".person button").First().Click(); // the form for a name and a job title too
        texts.AddRange(PageRig.Texts(admins.Markup).Where(t => t != password));

        var winner = Winner(rig, out _);
        winner.Find(".rewards .mini-btn").Click();
        texts.AddRange(PageRig.Texts(winner.Markup).Where(t => t is not ("For the team" or "For each member")));

        var organization = Organization(rig, WithActiveRepresentative(rig));
        organization.FindAll(".mini-btn").First(b => b.TextContent.Contains(rig.Sample.T("تعيينه", "Make lead representative"))).Click();
        organization.Find(".review-head .mini-btn").Click();
        texts.AddRange(PageRig.Texts(organization.Markup).Where(t => t is not ("Marketing" or "Computer Engineering") && !t.StartsWith("Field ")));

        var wrong = texts.Where(t => language == LanguageState.English ? RazorText.HasArabic(t) : t.Any(char.IsAsciiLetter) && !RazorText.HasArabic(t)
            && !t.Contains('@') && t is not ("TalentBridge" or "example.edu.jo") && !t.Contains(".example")).Distinct().ToList();
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }
}
