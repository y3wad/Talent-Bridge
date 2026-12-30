using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>An Admin's review of the applications with a university ID (flow 9, D116), and the Admin's home page.</summary>
public class AdminApplicationsTests
{
    private const string All = "api/verifications", One = "api/verifications/31", Proof = $"{One}/proof", Review = $"{One}/review";
    private const string Universities = "api/universities", Colleges = "api/universities/5/colleges";

    /// <summary>Two listed universities, one with the applicant's major under another ID, and a partner.</summary>
    private static AdminRig Rig(string language = LanguageState.English)
    {
        var rig = new AdminRig(language);
        rig.Answer(All, Array.Empty<object>()).Answer("api/challenges", Samples.Page())
            .On(Proof, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([0xFF, 0xD8, 0xFF]) { Headers = { ContentType = new("image/jpeg") } } })
            .Answer(Universities, new[]
            {
                new UniversityOption(5, "Coast University", false, null), new UniversityOption(6, "الجامعة الأردنية - University of Jordan", false, null),
                new UniversityOption(1, "Jordan Partner University", true, "uni.example"),
            })
            .Answer(Colleges, new[] { new CollegeOption(50, "Engineering", [new MajorOption(500, "Software Engineering"), new MajorOption(501, "Civil Engineering")]) })
            .Answer("api/universities/6/colleges", new[] { new CollegeOption(60, "Technology", [new MajorOption(600, "software engineering"), new MajorOption(601, "Networks")]) });
        rig.Rig.JSInterop.Setup<bool>("tb.showPicture", _ => true).SetResult(true);
        return rig;
    }

    private static IRenderedComponent<AdminApplication> Open(AdminRig rig, VerificationResponse application, params AttemptSummary[] others)
    {
        rig.Answer(One, new VerificationDetailResponse(application, others));
        var page = rig.Open<AdminApplication>(application.Id);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        return page;
    }

    private static void Pick(IRenderedComponent<AdminApplication> page, string field, string typed, string name)
    {
        page.Find($"#{field}").Input(typed);
        AngleSharp.Dom.IElement Line() => page.FindAll(".search-list li").First(li => Shown.Words(li.TextContent).StartsWith(name));
        page.WaitForAssertion(() => Line());
        Line().MouseDown();
        page.WaitForAssertion(() => Assert.False(page.Has(".search-list")));
    }

    private static AngleSharp.Dom.IElement Approval(IRenderedComponent<AdminApplication> page) => page.FindAll(".decision form")[0];
    private static AngleSharp.Dom.IElement Rejection(IRenderedComponent<AdminApplication> page) => page.FindAll(".decision form")[1];
    private static string? Value(IRenderedComponent<AdminApplication> page, string field) => page.Find($"#{field}").GetAttribute("value");

    // ---------- the list ----------

    [Theory]
    [InlineData("admin/applications", "?status=Pending&method=StudentIdProof")]
    [InlineData("admin/applications?show=nonsense", "?status=Pending&method=StudentIdProof")]
    [InlineData("admin/applications?show=approved", "?status=Verified&method=StudentIdProof")]
    [InlineData("admin/applications?show=rejected", "?status=Rejected&method=StudentIdProof")]
    [InlineData("admin/applications?show=all", "?method=StudentIdProof")] // never those who registered with a university email
    public void The_address_says_what_is_shown(string address, string asked)
    {
        using var rig = Rig();
        rig.Answer(All, new[] { rig.Sample.Application });

        var page = rig.OpenAt<AdminApplications>(address);

        page.WaitForAssertion(() => Assert.Contains("Huda Omar Salem", page.Text(".row-card")));
        Assert.Equal(asked, Assert.Single(rig.Calls(All)).Query);
        Assert.Equal("admin/applications/31", page.Find(".row-card h3 a").GetAttribute("href"));
    }

    [Theory]
    [InlineData(LanguageState.English, "Suspicious", "Picture not checked", "(not in the list)")]
    [InlineData(LanguageState.Arabic, "يحتاج إلى تدقيق", "لم تُفحص الصورة", "(ليست في القائمة)")]
    public void A_line_says_what_needs_care(string language, string suspicious, string notChecked, string notListed)
    {
        using var rig = Rig(language);
        rig.Answer(All, new[] { rig.Sample.Application, rig.Sample.Suspicious, rig.Sample.TypedUniversity });

        var page = rig.OpenAt<AdminApplications>("admin/applications");

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".row-card").Count));
        Assert.Equal([suspicious, notChecked], page.FindAll(".row-card .stage").Select(s => s.TextContent));
        Assert.Contains(notListed, page.FindAll(".row-card")[2].TextContent);
    }

    [Fact]
    public void The_search_and_the_pages_need_no_new_call()
    {
        using var rig = Rig();
        rig.Answer(All, Enumerable.Range(1, 45).Select(i => rig.Sample.Application with { Id = i, FullName = $"Student {i}", Email = i == 44 ? "lina@mail.example" : "x@mail.example" }).ToArray());
        var page = rig.OpenAt<AdminApplications>("admin/applications?page=3");
        page.WaitForAssertion(() => Assert.Equal(["Student 41", "Student 42", "Student 43", "Student 44", "Student 45"], page.FindAll(".row-card h3").Select(h => h.TextContent)));
        Assert.Contains("45 applications", page.Text());

        page.Find("#a-search").Change(" LINA ");

        page.WaitForAssertion(() => Assert.Equal("admin/applications?search=LINA", rig.Address));
        page.WaitForAssertion(() => Assert.Equal("Student 44", Assert.Single(page.FindAll(".row-card h3")).TextContent));
        page.Find("#a-search").Change("nobody");
        page.WaitForAssertion(() => Assert.Contains("Nothing matches this search", page.Text(".empty-box")));
        Assert.Single(rig.Calls(All));
    }

    [Fact]
    public void A_page_that_does_not_exist_is_the_last_one()
    {
        using var rig = Rig();
        rig.Answer(All, new[] { rig.Sample.Application });

        var page = rig.OpenAt<AdminApplications>("admin/applications?page=9");

        page.WaitForAssertion(() => Assert.Single(page.FindAll(".row-card")));
    }

    [Fact]
    public void An_empty_queue_is_good_news()
    {
        using var rig = Rig();

        var page = rig.OpenAt<AdminApplications>("admin/applications");

        page.WaitForAssertion(() => Assert.Contains("No application waits for review", page.Text(".empty-box")));
    }

    // ---------- one application ----------

    [Fact]
    public void The_page_shows_the_picture_next_to_what_the_student_typed()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Suspicious with { AiCheck = new(true, 0.81, ["The face looks AI-generated or edited (detector score 0.81).", "Something new."]) },
            new AttemptSummary(12, VerificationMethod.StudentIdProof, VerificationStatus.Rejected, Samples.Now.AddDays(-9), Samples.Now.AddDays(-8), "The picture is too dark."));

        page.WaitForAssertion(() => Assert.False(page.Find(".id-picture").HasAttribute("hidden")));
        var drawn = Assert.Single(rig.Rig.JSInterop.Invocations["tb.showPicture"]);
        Assert.Equal("image/jpeg", drawn.Arguments[2]);
        Assert.All(["Huda Omar Salem", "Coast University", "Software Engineering, Engineering", "81%", "Suspicious", "detector score 0.81", "Something new.", "The picture is too dark."],
            text => Assert.Contains(text, page.Text()));
        Assert.Equal("admin/applications/12", page.Find(".row-card a").GetAttribute("href"));

        page.Button("Enlarge").Click();
        Assert.True(page.Has(".id-picture.large"));
        Assert.Equal("true", page.Button("Show the whole card").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Without_an_answer_of_the_check_a_person_looks_closely()
    {
        using var rig = Rig();

        var page = Open(rig, rig.Sample.Application with { AiCheck = null });

        Assert.Contains("The automatic check did not work", page.Text());
    }

    [Fact]
    public void A_deleted_picture_says_when_and_is_not_asked_for()
    {
        using var rig = Rig();

        var page = Open(rig, rig.Sample.Application with { Status = VerificationStatus.Rejected, ProofAvailable = false, ProofDeletedAt = Samples.Now, ReviewNote = "Not a card." });

        Assert.Contains("The picture was deleted on 26 December 2026", page.Text());
        Assert.Empty(rig.Calls(Proof));
        Assert.False(page.Has(".decision"));
        Assert.Contains("Not a card.", page.Text());
    }

    [Fact]
    public void A_picture_that_did_not_arrive_can_be_asked_for_again()
    {
        using var rig = Rig();
        var working = false;
        rig.On(Proof, _ => working ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1]) } : FakeApi.Problem(HttpStatusCode.NotFound, "The ID image is missing from file storage."));
        var page = Open(rig, rig.Sample.Application);
        page.WaitForAssertion(() => Assert.Contains("missing from file storage", page.Text(".id-panel")));
        Assert.True(page.Has(".decision")); // the decision does not wait for it

        working = true;
        page.Button("Try again").Click();

        page.WaitForAssertion(() => Assert.False(page.Find(".id-picture").HasAttribute("hidden")));
    }

    [Fact]
    public void A_picture_that_the_browser_cannot_show_says_so()
    {
        using var rig = Rig();
        rig.Rig.JSInterop.Setup<bool>("tb.showPicture", _ => true).SetResult(false);

        var page = Open(rig, rig.Sample.Application);

        page.WaitForAssertion(() => Assert.Contains("the browser cannot show it", page.Text(".id-panel")));
    }

    [Fact]
    public void An_unknown_application_says_so()
    {
        using var rig = Rig();

        var page = rig.Open<AdminApplication>(99);

        page.WaitForAssertion(() => Assert.Contains("This application was not found", page.Text()));
    }

    // ---------- the decision ----------

    [Fact]
    public void Approving_sends_the_university_and_the_major_and_leads_to_the_next()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application);
        page.WaitForAssertion(() => Assert.Equal("Software Engineering", Value(page, "a-major")));
        Assert.Equal("Coast University", Value(page, "a-university"));
        rig.Answer(Review, new VerificationDetailResponse(rig.Sample.Application with { Status = VerificationStatus.Verified, ReviewedBy = new(1, "Huda Salem"), ReviewedAt = Samples.Now }, []))
            .Answer(All, new[] { rig.Sample.Application with { Id = 40 }, rig.Sample.Application with { Id = 41 } });

        Approval(page).Submit();

        page.WaitForAssertion(() => Assert.Contains("The student can sign in now", page.Text(".notice")));
        Assert.Equal(("True", "5", "500", null), (rig.Sent(Review, "approve"), rig.Sent(Review, "universityId"), rig.Sent(Review, "majorId"), rig.Sent(Review, "note")));
        Assert.False(page.Has(".decision"));
        Assert.Contains("Huda Salem", page.Text("aside"));
        page.WaitForAssertion(() => Assert.Equal("admin/applications/40", page.Find("aside a.btn").GetAttribute("href")));
    }

    [Fact]
    public void The_major_can_be_corrected_but_not_removed()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application);
        page.WaitForAssertion(() => Assert.Equal("Software Engineering", Value(page, "a-major")));
        Assert.True(page.Find("#a-major").HasAttribute("required"));

        page.Find("#a-major").Input("");
        page.Find("#a-major").Blur();
        Approval(page).Submit();
        Assert.Empty(rig.Calls(Review)); // the API would keep the student's own choice

        Pick(page, "a-major", "civil", "Civil Engineering");
        Approval(page).Submit();

        page.WaitForAssertion(() => Assert.Equal("501", rig.Sent(Review, "majorId")));
    }

    [Fact]
    public void At_another_university_the_major_with_the_same_name_is_taken()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application);
        page.WaitForAssertion(() => Assert.Equal("Software Engineering", Value(page, "a-major")));

        Pick(page, "a-university", "jordan", "الجامعة الأردنية - University of Jordan");

        page.WaitForAssertion(() => Assert.Equal("software engineering", Value(page, "a-major")));
        Approval(page).Submit();
        page.WaitForAssertion(() => Assert.Equal(("6", "600"), (rig.Sent(Review, "universityId"), rig.Sent(Review, "majorId"))));
    }

    [Fact]
    public void Partners_are_not_in_the_list_to_link()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application);
        page.WaitForAssertion(() => Assert.True(page.Has("#a-major")));

        page.Find("#a-university").Input("partner");

        page.WaitForAssertion(() => Assert.Equal("No results", page.Text(".search-list li")));
    }

    [Fact]
    public void Without_a_major_the_field_may_stay_empty()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application with { Major = null });
        page.WaitForAssertion(() => Assert.False(page.Find("#a-major").HasAttribute("required")));

        page.Find("#a-major").Input("typed but not taken");
        page.Find("#a-major").Blur();
        Approval(page).Submit();
        Assert.Empty(rig.Calls(Review));

        page.Find("#a-major").Input("");
        Approval(page).Submit();

        page.WaitForAssertion(() => Assert.Equal(("5", null), (rig.Sent(Review, "universityId"), rig.Sent(Review, "majorId"))));
    }

    [Fact]
    public void Without_its_majors_a_university_cannot_be_approved_before_a_new_try()
    {
        using var rig = Rig();
        var working = false;
        rig.On(Colleges, _ => working ? FakeApi.Json(HttpStatusCode.OK, "[]") : FakeApi.Problem(HttpStatusCode.InternalServerError, "Oops"));
        var page = Open(rig, rig.Sample.Application);
        page.WaitForAssertion(() => Assert.True(page.Has(".decision .loading-failed")));
        Assert.True(page.Button("Approve and create the account").HasAttribute("disabled"));

        working = true;
        page.Button("Try again").Click();

        page.WaitForAssertion(() => Assert.Contains("This university has no majors yet", page.Text(".decision")));
        Assert.False(page.Button("Approve and create the account").HasAttribute("disabled"));
    }

    [Fact]
    public void A_typed_name_offers_the_ones_that_are_alike_first()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.TypedUniversity with { NewUniversityName = "Univ. of Jordan" });
        page.WaitForAssertion(() => Assert.Contains("Similar names in the list", page.Text(".decision")));
        Assert.Equal("الجامعة الأردنية - University of Jordan", Assert.Single(page.FindAll(".alike button")).TextContent);
        Assert.Contains("Jordan Partner University", page.Text(".alike .row-facts"));
        Assert.Contains("Partner: its students register with their university email", page.Text(".alike .row-facts"));
        Approval(page).Submit();
        Assert.Empty(rig.Calls(Review)); // nothing is chosen for the Admin

        page.Find(".alike button").Click();

        page.WaitForAssertion(() => Assert.Equal("الجامعة الأردنية - University of Jordan", Value(page, "a-university")));
        page.WaitForAssertion(() => Assert.True(page.Has("#a-major")));
        Approval(page).Submit();
        page.WaitForAssertion(() => Assert.Equal("6", rig.Sent(Review, "universityId")));
    }

    [Fact]
    public void A_name_like_no_other_is_added_as_a_new_university()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.TypedUniversity);
        page.WaitForAssertion(() => Assert.True(page.Find("input[value=new]").HasAttribute("checked")));
        Assert.False(page.Has("#a-university"));
        Assert.Equal("admin/organizations", page.Find(".decision .hint a").GetAttribute("href"));

        Approval(page).Submit();

        page.WaitForAssertion(() => Assert.Equal(("True", null), (rig.Sent(Review, "approve"), rig.Sent(Review, "universityId"))));
    }

    [Fact]
    public void A_university_that_became_a_partner_can_only_be_rejected_or_changed()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application with { University = new(1, "Jordan Partner University", true) });

        Assert.Contains("has become a partner", page.Text(".decision .notice"));
        Approval(page).Submit();

        Assert.Empty(rig.Calls(Review));
    }

    [Fact]
    public void Rejecting_needs_a_note()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application);
        page.Find("#a-note").Change("  ");
        Rejection(page).Submit();
        Assert.Empty(rig.Calls(Review));
        rig.Answer(Review, new VerificationDetailResponse(rig.Sample.Application with { Status = VerificationStatus.Rejected, ReviewNote = "The name is not readable." }, []));

        page.Find("#a-note").Change(" The name is not readable. ");
        Rejection(page).Submit();

        page.WaitForAssertion(() => Assert.Contains("Rejected. The student reads the reason", page.Text(".notice")));
        Assert.Equal(("False", "The name is not readable.", null), (rig.Sent(Review, "approve"), rig.Sent(Review, "note"), rig.Sent(Review, "universityId")));
        Assert.False(page.Has("aside a.btn")); // nothing else waits
    }

    [Fact]
    public void Another_admins_decision_is_shown_with_the_refusal()
    {
        using var rig = Rig(LanguageState.Arabic);
        var page = Open(rig, rig.Sample.Application);
        rig.Refuse(Review, HttpStatusCode.Conflict, "This application has already been reviewed.")
            .Answer(One, new VerificationDetailResponse(rig.Sample.Application with { Status = VerificationStatus.Rejected, ReviewNote = "البطاقة منتهية" }, []));

        page.Find("#a-note").Change("غير واضحة");
        Rejection(page).Submit();

        page.WaitForAssertion(() => Assert.Contains("قرر مشرف آخر في هذا الطلب قبلك", page.Text(".api-problem")));
        page.WaitForAssertion(() => Assert.Contains("البطاقة منتهية", page.Text("aside")));
        Assert.False(page.Has(".decision"));
    }

    [Fact]
    public void After_another_refusal_what_was_typed_stays()
    {
        using var rig = Rig();
        var page = Open(rig, rig.Sample.Application);
        rig.Refuse(Review, HttpStatusCode.ServiceUnavailable, "Try later.");

        page.Find("#a-note").Change("Not readable.");
        Rejection(page).Submit();

        page.WaitForAssertion(() => Assert.Contains("Try later.", page.Text(".api-problem")));
        Assert.Equal("Not readable.", page.Find("#a-note").GetAttribute("value"));
    }

    // ---------- deleting a rejected application (D132) ----------

    private static VerificationResponse Rejected(AdminRig rig, int id = 31, string name = "Huda Omar Salem") =>
        rig.Sample.Application with { Id = id, FullName = name, Status = VerificationStatus.Rejected, ReviewNote = "The picture is too dark." };

    [Theory]
    [InlineData(LanguageState.English, "Delete application", "This cannot be undone.", "Delete permanently", "The application of Huda Omar Salem is permanently deleted.")]
    [InlineData(LanguageState.Arabic, "حذف الطلب", "لا يمكن التراجع عن ذلك.", "حذف نهائي", "حُذف طلب Huda Omar Salem نهائياً.")]
    public void A_rejected_application_is_deleted_from_the_list_after_a_question(string language, string button, string warning, string answer, string told)
    {
        using var rig = Rig(language);
        rig.Answer(All, new[] { Rejected(rig), Rejected(rig, 32, "Lina Aziz") }).On(One, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var page = rig.OpenAt<AdminApplications>("admin/applications?show=rejected");
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".row-card").Count));

        page.FindAll(".row-card button").First(b => Shown.Words(b.TextContent) == button).Click();
        Assert.Contains(warning, page.Text(".confirm-box"));
        Assert.Empty(rig.Calls(One)); // only asked so far

        page.Button(answer).Click();

        page.WaitForAssertion(() => Assert.Contains(told, page.Text(".notice")));
        Assert.Equal(HttpMethod.Delete, Assert.Single(rig.Calls(One)).Method);
        Assert.Contains("Lina Aziz", Assert.Single(page.FindAll(".row-card")).TextContent);
        Assert.Single(rig.Calls(All)); // the list is not asked for again
    }

    [Fact]
    public void Only_rejected_applications_have_the_button()
    {
        using var rig = Rig();
        rig.Answer(All, new[] { rig.Sample.Application, rig.Sample.Application with { Id = 40, Status = VerificationStatus.Verified }, Rejected(rig, 41, "Lina Aziz") });

        var page = rig.OpenAt<AdminApplications>("admin/applications?show=all");

        page.WaitForAssertion(() => Assert.Equal([false, false, true], page.FindAll(".row-card").Select(r => r.TextContent.Contains("Delete application"))));
        foreach (var status in new[] { VerificationStatus.Pending, VerificationStatus.Verified })
            Assert.DoesNotContain("Delete application", Open(rig, rig.Sample.Application with { Status = status }).Text());
    }

    [Fact]
    public void The_page_of_a_deleted_application_keeps_the_other_attempts()
    {
        using var rig = Rig();
        var page = Open(rig, Rejected(rig), new AttemptSummary(12, VerificationMethod.StudentIdProof, VerificationStatus.Rejected, Samples.Now.AddDays(-9), Samples.Now.AddDays(-8), "Not a card."));
        rig.On(One, _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        page.Button("Delete application").Click();
        page.Button("Delete permanently").Click();

        page.WaitForAssertion(() => Assert.Contains("The application is permanently deleted", page.Text(".empty-box")));
        Assert.Contains("can apply again", page.Text(".empty-box"));
        Assert.False(page.Has(".review-head"));
        Assert.Contains("Deleted", page.Text(".crumbs"));
        Assert.Equal("admin/applications/12", page.Find(".row-card a").GetAttribute("href"));
    }

    [Fact]
    public void Nobody_is_told_to_apply_again_who_has_an_account()
    {
        using var rig = Rig();
        var page = Open(rig, Rejected(rig), new AttemptSummary(44, VerificationMethod.StudentIdProof, VerificationStatus.Verified, Samples.Now, Samples.Now, null));
        rig.On(One, _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        page.Button("Delete application").Click();
        page.Button("Delete permanently").Click();

        page.WaitForAssertion(() => Assert.Contains("permanently deleted", page.Text(".empty-box")));
        Assert.DoesNotContain("apply again", page.Text());
    }

    [Fact]
    public void A_deletion_that_fails_says_so_and_the_application_stays()
    {
        using var rig = Rig(LanguageState.Arabic);
        rig.Answer(All, new[] { Rejected(rig) }).Refuse(One, HttpStatusCode.Conflict, "Only a rejected application can be deleted.");
        var page = rig.OpenAt<AdminApplications>("admin/applications?show=rejected");
        page.WaitForAssertion(() => Assert.True(page.HasButton("حذف الطلب")));

        page.Button("حذف الطلب").Click();
        page.Button("حذف نهائي").Click();

        page.WaitForAssertion(() => Assert.Contains("لا يُحذف إلا الطلب المرفوض.", page.Text(".api-problem")));
        Assert.Single(page.FindAll(".row-card"));
        Assert.False(page.Has(".notice"));
    }

    [Fact]
    public void An_application_that_another_admin_deleted_first_is_gone_too()
    {
        using var rig = Rig();
        rig.Answer(All, new[] { Rejected(rig) }).Refuse(One, HttpStatusCode.NotFound, "Application not found.");
        var page = rig.OpenAt<AdminApplications>("admin/applications?show=rejected");
        page.WaitForAssertion(() => Assert.True(page.HasButton("Delete application")));

        page.Button("Delete application").Click();
        page.Button("Delete permanently").Click();

        page.WaitForAssertion(() => Assert.Contains("permanently deleted", page.Text(".notice")));
        Assert.False(page.Has(".row-card"));
    }

    // ---------- the home page and the sidebar ----------

    [Fact]
    public void The_home_page_shows_what_waits()
    {
        using var rig = Rig();
        rig.Answer(All, Enumerable.Range(1, 7).Select(i => rig.Sample.Application with { Id = i }).ToArray())
            .Answer("api/challenges", Samples.Page(rig.Sample.Waiting))
            .Answer(ThreadSummaryResponse.List, new[] { rig.Sample.Talk, rig.Sample.Report });

        var page = rig.Open<AdminDashboard>();

        page.WaitForAssertion(() => Assert.Equal(7, page.FindAll(".row-card").Count)); // five applications, a challenge, and the conversation that nobody took
        Assert.Contains("All of them: 7", page.Text());
        Assert.Equal([$"admin/challenges/{Samples.ChallengeId}", "admin/support/62"], page.FindAll(".row-card a").TakeLast(2).Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public void A_home_page_without_an_answer_can_try_again()
    {
        using var rig = Rig();
        rig.Refuse(All, HttpStatusCode.InternalServerError, "Oops").Answer(ThreadSummaryResponse.List, Array.Empty<object>());
        var page = rig.Open<AdminDashboard>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("Try again")));
        rig.Answer(All, Array.Empty<object>());

        page.Button("Try again").Click();

        page.WaitForAssertion(() => Assert.Contains("No application waits for review", page.Text()));
        Assert.Contains("No challenge waits", page.Text());
        Assert.Contains("No conversation waits for an Admin", page.Text());
    }

    [Fact]
    public void The_sidebar_counts_the_applications()
    {
        using var rig = Rig();
        rig.Answer(All, new[] { rig.Sample.Application, rig.Sample.Suspicious });

        var layout = rig.Rig.Render<AdminLayout>();

        layout.WaitForAssertion(() => Assert.Equal("2", layout.Find(".side-nav a[href='admin/applications'] .nav-count").TextContent));
    }

    // ---------- names that are alike ----------

    [Theory]
    [InlineData("الاردنيه", "الجامعة الأردنية - University of Jordan", 1)]
    [InlineData("The University of Jordan", "الجامعة الأردنية - University of Jordan", 1)]
    [InlineData("Jordan Univ. of Science & Technology", "Jordan University of Science and Technology", 3)]
    [InlineData("جامعة اليرموك", "الجامعة الأردنية", 0)]
    [InlineData("Yarmouk University College", "University of Jordan", 0)]
    [InlineData("جامعة", "جامعة اليرموك", 0)]
    public void Common_words_do_not_make_two_names_alike(string typed, string listed, int shared) =>
        Assert.Equal(shared, UniversityNames.Shared(typed, listed));
}
