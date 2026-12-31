using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.University;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>
/// The work of a university's representatives (D117): teams that ask to represent it, colleges and majors, students and the
/// changes of their majors, and what the sidebar and the home page say about it.
/// </summary>
public class UniversityTests
{
    private const int Engineering = 11, Science = 12;
    private static readonly string Team = $"api/teams/{Samples.TeamId}/representation";
    private const string One = $"{UniversityRig.Transfers}/41";

    private static string[] Buttons(AngleSharp.Dom.IElement part) => [.. part.QuerySelectorAll("button").Select(b => Shown.Words(b.TextContent)).Where(t => t.Length > 0)];
    private static AngleSharp.Dom.IElement Press(AngleSharp.Dom.IElement part, string text) =>
        Assert.Single(part.QuerySelectorAll("button"), b => Shown.Words(b.TextContent) == text);

    private static void Pick<T>(IRenderedComponent<T> page, string typed, string name) where T : IComponent
    {
        page.Find(".major-form input").Input(typed);
        page.PressLine(text => text.StartsWith(name));
    }

    // ---------- the sidebar ----------

    [Theory]
    [InlineData(null, "1", "1", "2")]   // the lead answers everything, and only the lead answers companies
    [InlineData(Science, "1", "1")]     // only what reaches the own college
    public void The_sidebar_counts_what_this_representative_can_answer(int? college, params string[] counts)
    {
        using var rig = new UniversityRig(college);
        var s = rig.Sample;
        rig.Answer(UniversityRig.Requests, new[] { s.Request, s.Request with { TeamId = Samples.OtherTeamId, Stage = TeamStage.Missed } }) // too late for an answer
            .Answer(UniversityRig.Transfers, new[] { s.Transfer, s.Transfer with { Id = 42, From = s.Transfer.To, To = s.Transfer.From } })
            .Answer(CollaborationResponse.List, Samples.Requests(s.Asking(canAnswer: college is null), s.Asking(canAnswer: false))); // the company's change to the second one is being checked

        var layout = rig.Rig.Render<UniversityLayout>();

        layout.WaitForAssertion(() => Assert.Equal(counts, layout.FindAll(".nav-count").Select(c => c.TextContent)));
        Assert.All(rig.Calls(UniversityRig.Transfers), c => Assert.Equal("?status=Pending", c.Query));
        Assert.Equal(college is null, rig.Calls(CollaborationResponse.List).Count > 0);
    }

    [Fact]
    public void Another_account_on_its_way_out_asks_for_nothing()
    {
        using var rig = new RepresentativeRig("rep@company.example", 9);

        rig.Rig.Render<UniversityLayout>();

        Assert.Empty(rig.Calls(UniversityRig.Requests));
    }

    // ---------- teams that ask to represent the university ----------

    [Theory]
    [InlineData("university/requests", "", 1)]
    [InlineData("university/requests?show=nonsense", "", 1)]
    [InlineData("university/requests?show=unanswered", "", 1)]
    [InlineData("university/requests?show=approved", "?status=Approved", 2)]
    [InlineData("university/requests?show=declined", "?status=Declined", 2)]
    public void The_address_says_which_requests_are_shown(string address, string asked, int shown)
    {
        using var rig = new UniversityRig();
        rig.Answer(UniversityRig.Requests, new[] { rig.Sample.Request, rig.Sample.Request with { TeamId = Samples.OtherTeamId, Stage = TeamStage.Finished } });

        var page = rig.OpenAt<UniversityRequests>(address);

        page.WaitForAssertion(() => Assert.Equal(shown, page.FindAll(".team-request").Count));
        Assert.Equal(asked, Assert.Single(rig.Calls(UniversityRig.Requests)).Query);
        if (address.EndsWith("unanswered"))
        {
            Assert.Contains("Ended without an answer", page.Text(".team-request"));
            Assert.Equal(["About the challenge"], Buttons(page.Find(".team-request"))); // the API would refuse an answer
        }
    }

    [Fact]
    public void A_request_shows_the_team_and_is_approved()
    {
        using var rig = new UniversityRig();
        rig.Answer($"{Team}/approve", rig.Sample.Request with { Representation = rig.Sample.Request.Representation with { Status = RepresentationStatus.Approved } });
        var page = rig.Open<UniversityRequests>();
        page.WaitForAssertion(() => Assert.True(page.Has(".team-request")));
        Assert.All(["The Pulse", "Predict pump failures", "10 days left", "Sara Ahmad", "Team leader", "Laith Omar", Samples.Friend], text => Assert.Contains(text, page.Text(".team-request")));
        var counted = rig.Calls(UniversityRig.Requests).Count;

        page.Button("Approve").Click();

        page.WaitForAssertion(() => Assert.Contains("Approved", page.Text(".team-request .stage")));
        Assert.False(page.HasButton("Approve") || page.HasButton("Decline"));
        page.WaitForAssertion(() => Assert.Equal(counted + 1, rig.Calls(UniversityRig.Requests).Count)); // the number in the sidebar follows
    }

    [Fact]
    public void Declining_asks_first_and_a_refusal_is_shown()
    {
        using var rig = new UniversityRig(language: LanguageState.Arabic);
        rig.Refuse($"{Team}/decline", HttpStatusCode.Conflict, "This request was already decided.");
        var page = rig.Open<UniversityRequests>();
        page.WaitForAssertion(() => Assert.True(page.Has(".team-request")));

        page.Button("رفض").Click();
        Assert.Empty(rig.Calls($"{Team}/decline"));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("رُدّ على هذا الطلب قبلك.", page.Text(".api-problem")));
    }

    [Fact]
    public void The_challenge_can_be_read_before_answering()
    {
        using var rig = new UniversityRig(Engineering);
        var path = $"api/challenges/{Samples.ChallengeId}";
        rig.Answer(path, rig.Sample.Challenge);
        var page = rig.Open<UniversityRequests>();
        page.WaitForAssertion(() => Assert.True(page.Has(".team-request")));

        for (var press = 0; press < 3; press++)
            page.Button("About the challenge").Click();

        page.WaitForAssertion(() => Assert.All(["Example Company", "What the problem is", "The first objective", "Accuracy"], text => Assert.Contains(text, page.Text(".about-challenge"))));
        Assert.Single(rig.Calls(path)); // read once
    }

    // ---------- transfers between colleges ----------

    [Theory]
    [InlineData(null, "Accept", "Decline", "Cancel the request")]
    [InlineData(Science, "Accept", "Decline")]            // the college that would receive the student
    [InlineData(Engineering, "Cancel the request")]       // the college that asked
    public void Everybody_gets_the_answers_that_the_api_allows(int? college, params string[] buttons)
    {
        using var rig = new UniversityRig(college);
        var page = rig.Open<UniversityTransfers>();

        page.WaitForAssertion(() => Assert.Equal(buttons, Buttons(page.Find(".transfer"))));

        Assert.All(["Sara Ahmad", "Computer Engineering", "Engineering", "Chemistry", "Science", "eng@uni.example", "She asked for it"], text => Assert.Contains(text, page.Text(".transfer")));
        Assert.Equal("?status=Pending", Assert.Single(rig.Calls(UniversityRig.Transfers)).Query);
    }

    [Fact]
    public void An_accepted_transfer_shows_who_accepted_it()
    {
        using var rig = new UniversityRig(Science);
        rig.Answer($"{One}/accept", rig.Sample.Transfer with { Status = MajorTransferStatus.Accepted, DecidedByEmail = "sci@uni.example", DecidedAt = Samples.Now });
        var page = rig.Open<UniversityTransfers>();
        page.WaitForAssertion(() => Assert.True(page.Has(".transfer")));

        page.Button("Accept").Click();

        page.WaitForAssertion(() => Assert.EndsWith("Accepted by sci@uni.example, 26 December 2026", page.Text(".transfer")));
        Assert.Empty(Buttons(page.Find(".transfer")));
        page.WaitForAssertion(() => Assert.Equal(2, rig.Calls(UniversityRig.Transfers).Count));
    }

    /// <summary>The student's major changed in the meantime: the API closes the request and nothing moves (D56).</summary>
    [Theory]
    [InlineData(LanguageState.English, "Accept", "the student's major changed since the request")]
    [InlineData(LanguageState.Arabic, "قبول النقل", "لم يعد مطلوباً: تغيّر تخصص الطالب بعد الطلب.")]
    public void Accepting_too_late_says_why_nothing_moved(string language, string accept, string why)
    {
        using var rig = new UniversityRig(language: language);
        rig.Answer($"{One}/accept", rig.Sample.Transfer with { Status = MajorTransferStatus.Cancelled, DecidedByEmail = "lead@uni.example", DecidedAt = Samples.Now, DecisionNote = "No longer needed: the student's major changed since the request." });
        var page = rig.Open<UniversityTransfers>();
        page.WaitForAssertion(() => Assert.True(page.Has(".transfer")));

        page.Button(accept).Click();

        page.WaitForAssertion(() => Assert.Contains(why, page.Text(".transfer")));
    }

    [Theory]
    [InlineData(Science, "Decline", "decline", "Decline the transfer", "The college is full", "The college is full")]
    [InlineData(Science, "Decline", "decline", "Decline the transfer", "  ", null)]
    [InlineData(Engineering, "Cancel the request", "cancel", "Cancel the request", "A mistake", "A mistake")]
    public void Declining_and_cancelling_take_a_note(int college, string open, string way, string send, string typed, string? sent)
    {
        using var rig = new UniversityRig(college);
        rig.Answer($"{One}/{way}", rig.Sample.Transfer with { Status = way == "decline" ? MajorTransferStatus.Declined : MajorTransferStatus.Cancelled, DecidedByEmail = "x@uni.example", DecisionNote = sent });
        var page = rig.Open<UniversityTransfers>();
        page.WaitForAssertion(() => Assert.True(page.Has(".transfer")));

        page.Button(open).Click();
        page.Button("Back").Click();
        page.Button(open).Click();
        page.Find("textarea").Change(typed);
        Assert.True(page.HasButton(send));
        page.Find(".transfer form").Submit();

        page.WaitForAssertion(() => Assert.False(page.Has(".transfer form")));
        Assert.Equal(sent, rig.Sent($"{One}/{way}", "note"));
        Assert.Contains("\"note\"", rig.Calls($"{One}/{way}")[0].Body);
    }

    [Fact]
    public void All_transfers_have_their_own_address()
    {
        using var rig = new UniversityRig();
        rig.Answer(UniversityRig.Transfers, Enumerable.Range(1, 12).Select(i => rig.Sample.Transfer with { Id = i }));

        var page = rig.OpenAt<UniversityTransfers>("university/transfers?show=all&page=2");

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".transfer").Count));
        Assert.Equal("", Assert.Single(rig.Calls(UniversityRig.Transfers)).Query);
        Assert.Equal("university/transfers?show=all", page.Find("a[rel=prev]").GetAttribute("href"));
    }

    [Fact]
    public void The_backends_own_notes_are_known() =>
        Assert.All(TransferNotes.Known, note => Assert.Contains($"\"{note}\"", File.ReadAllText(Path.Combine(RazorText.Repository, "backend", "Organizations", "MajorTransferService.cs"))));

    // ---------- students ----------

    private static IRenderedComponent<UniversityStudents> Students(UniversityRig rig, string address = "university/students", int shown = 2)
    {
        var page = rig.OpenAt<UniversityStudents>(address);
        page.WaitForAssertion(() => Assert.Equal(shown, page.FindAll(".student").Count));
        return page;
    }

    private static AngleSharp.Dom.IElement Row<T>(IRenderedComponent<T> page, string name) where T : IComponent => Assert.Single(page.FindAll(".student"), s => s.TextContent.Contains(name));

    [Fact]
    public void The_lead_sees_all_students_and_filters_them()
    {
        using var rig = new UniversityRig();
        rig.Answer(UniversityRig.Transfers, Array.Empty<object>());
        var page = Students(rig, "university/students?search=sa&college=11");

        Assert.Equal("?collegeId=11&search=sa", Assert.Single(rig.Calls(UniversityRig.Students)).Query);
        Assert.All(["Computer Engineering · Engineering", "2 teams · 1 solution · 1 reward"], text => Assert.Contains(text, Shown.Words(Row(page, "Sara Ahmad").TextContent)));
        Assert.All(["No major yet", "No participation yet", "Set the major"], text => Assert.Contains(text, Shown.Words(Row(page, "Rana Sami").TextContent)));

        page.Find("#s-college").Change("none");

        Assert.Equal("university/students?search=sa&college=none", rig.Address);
        page.WaitForAssertion(() => Assert.Contains("Rana Sami", Assert.Single(page.FindAll(".student")).TextContent));
        Assert.Equal("?search=sa", rig.Calls(UniversityRig.Students).Last().Query); // the API has no filter for it
    }

    [Fact]
    public void A_college_representative_has_only_the_own_college()
    {
        using var rig = new UniversityRig(Engineering);

        var page = Students(rig, "university/students?college=12");

        Assert.Equal("Students of Engineering", page.Text("h1"));
        Assert.False(page.Has("#s-college"));
        Assert.Equal("", Assert.Single(rig.Calls(UniversityRig.Students)).Query);
        Assert.Contains("Waiting for a transfer to Chemistry", Shown.Words(Row(page, "Sara Ahmad").TextContent));
    }

    [Fact]
    public void A_full_list_says_that_there_may_be_more()
    {
        using var rig = new UniversityRig();
        rig.Answer(UniversityRig.Students, Enumerable.Range(0, 500).Select(i => rig.Sample.Student with { Email = $"s{i}@uni.example" }));

        var page = Students(rig, "university/students?page=25", 20);

        Assert.Contains("500 students. These are the first 500 by name.", page.Text(".found"));
        Assert.Contains("Page 25 of 25", page.Text(".pager"));
    }

    [Fact]
    public void The_lead_changes_a_major_directly()
    {
        using var rig = new UniversityRig();
        var path = $"{UniversityRig.Students}/new%40uni.example/major";
        rig.Answer(path, new StudentMajorResponse(new(120, "Chemistry"), rig.Sample.Science));
        var page = Students(rig);

        Press(Row(page, "Rana Sami"), "Set the major").Click();
        Pick(page, "chem", "Chemistry");
        Assert.True(page.HasButton("Save the major"));
        page.Find(".major-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Rana Sami, the major is now: Chemistry (Science)", Shown.Words(Row(page, "Rana Sami").TextContent)));
        Assert.Equal("120", rig.Sent(path, "majorId"));
        Assert.Equal(2, rig.Calls(UniversityRig.Students).Count);
    }

    [Fact]
    public void The_message_stays_when_the_student_leaves_the_list()
    {
        using var rig = new UniversityRig();
        rig.Answer($"{UniversityRig.Students}/new%40uni.example/major", new StudentMajorResponse(new(120, "Chemistry"), rig.Sample.Science));
        var page = Students(rig, "university/students?college=none", 1);
        rig.Answer(UniversityRig.Students, new[] { rig.Sample.Student });

        Press(Row(page, "Rana Sami"), "Set the major").Click();
        Pick(page, "chem", "Chemistry");
        page.Find(".major-form").Submit();

        page.WaitForAssertion(() => Assert.Equal(("Rana Sami, the major is now: Chemistry (Science)", 0), (page.Text(".notice"), page.FindAll(".student").Count)));
    }

    [Fact]
    public void A_college_representative_changes_inside_the_college_and_asks_for_another_one()
    {
        using var rig = new UniversityRig(Engineering);
        var direct = $"{UniversityRig.Students}/{Uri.EscapeDataString(Samples.Me)}/major";
        rig.Answer(direct, new StudentMajorResponse(new(111, "Water Engineering"), rig.Sample.Engineering)).Answer(UniversityRig.Transfers, Array.Empty<object>());
        var page = Students(rig);

        // inside the college
        Press(Row(page, "Sara Ahmad"), "Change the major").Click();
        page.Find(".major-form input").Input("engineering");
        page.WaitForAssertion(() => Assert.Equal(["Water Engineering"], page.FindAll(".search-list li bdi:first-child").Select(b => b.TextContent).Where(t => t != "Engineering"))); // not the one the student has
        Pick(page, "water", "Water Engineering");
        page.Find(".major-form").Submit();
        page.WaitForAssertion(() => Assert.Equal("111", rig.Sent(direct, "majorId")));

        // in another one
        rig.Answer(UniversityRig.Transfers, rig.Sample.Transfer);
        page.WaitForAssertion(() => Assert.False(page.Has(".major-form")));
        Press(Row(page, "Sara Ahmad"), "Change the major").Click();
        Pick(page, "chem", "Chemistry");
        Assert.Contains("This major is in another college: Science.", page.Text(".major-form"));
        page.Find(".major-form textarea").Change(" She asked for it ");
        Assert.True(page.HasButton("Request the transfer"));
        page.Find(".major-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("transfer requested to: Chemistry (Science)", Shown.Words(Row(page, "Sara Ahmad").TextContent)));
        Assert.Equal((Samples.Me, "120", "She asked for it"), (rig.Sent(UniversityRig.Transfers, "studentEmail"), rig.Sent(UniversityRig.Transfers, "toMajorId"), rig.Sent(UniversityRig.Transfers, "note")));
        Assert.Single(rig.Calls(direct));
    }

    [Fact]
    public void A_second_transfer_is_not_asked_for_but_a_direct_change_still_works()
    {
        using var rig = new UniversityRig(Engineering);
        var page = Students(rig);
        Press(Row(page, "Sara Ahmad"), "Change the major").Click();

        Pick(page, "chem", "Chemistry");
        Assert.Contains("Cancel it first", page.Text(".major-form"));
        Assert.True(page.Button("Request the transfer").HasAttribute("disabled"));

        Pick(page, "water", "Water Engineering");
        Assert.Contains("This change cancels the transfer that is waiting for an answer.", page.Text(".major-form"));
        Assert.False(page.Button("Save the major").HasAttribute("disabled"));
    }

    [Fact]
    public void A_refused_change_keeps_the_form()
    {
        using var rig = new UniversityRig(language: LanguageState.Arabic);
        rig.Refuse($"{UniversityRig.Students}/new%40uni.example/major", HttpStatusCode.NotFound, "Student not found at this university.");
        var page = Students(rig);

        Press(Row(page, "رنا سامي"), "تحديد التخصص").Click();
        page.Find(".major-form").Submit(); // nothing is picked yet
        Assert.Empty(rig.Calls($"{UniversityRig.Students}/new%40uni.example/major"));
        Pick(page, "كيمياء", "الكيمياء");
        page.Find(".major-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("لم نجد هذا الطالب في الجامعة.", page.Text(".major-form .api-problem")));
    }

    [Fact]
    public void A_representative_without_a_college_is_told_so()
    {
        using var rig = new UniversityRig(0, LanguageState.Arabic);
        rig.Refuse(UniversityRig.Students, HttpStatusCode.Forbidden, "This representative has no college yet. The university's lead representative places them in one.");

        var page = rig.Open<UniversityStudents>();

        page.WaitForAssertion(() => Assert.Contains("لست في كلية بعد.", page.Text()));
    }

    [Fact]
    public void An_admin_sets_the_major_of_a_student()
    {
        using var rig = new AdminRig();
        var path = $"{UniversityRig.Students}/new%40uni.example/major";
        rig.Answer(UniversityRig.Colleges, rig.Sample.Colleges).Answer(UniversityRig.Students, new[] { rig.Sample.NewStudent }).Answer(UniversityRig.Transfers, Array.Empty<object>())
            .Answer(UniversityRig.Details, rig.Sample.UniversityDetails).Answer(path, new StudentMajorResponse(new(120, "Chemistry"), rig.Sample.Science));
        var page = rig.Open<AdminStudents>(1);
        page.WaitForAssertion(() => Assert.True(page.Has(".student")));
        Assert.Contains("Example University", page.Text(".crumbs"));

        page.Button("Set the major").Click();
        Pick(page, "chem", "Chemistry");
        page.Find(".major-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("120", rig.Sent(path, "majorId")));
    }

    // ---------- colleges and majors ----------

    private static IRenderedComponent<UniversityColleges> Colleges(UniversityRig rig)
    {
        var page = rig.Open<UniversityColleges>();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".college").Count));
        return page;
    }

    [Fact]
    public void The_lead_adds_a_college_and_renames_one()
    {
        using var rig = new UniversityRig();
        var page = Colleges(rig);
        page.WaitForAssertion(() => Assert.Equal(["2 majors", "25 students", "1 representative"], page.Find(".college .row-facts").Children.Select(c => c.TextContent)));

        page.Button("Add a college").Click();
        page.Find("#new-college").Change(" Law ");
        rig.Answer(UniversityRig.Colleges, new CollegeOption(13, "Law", []));
        page.Find(".college-new form").Submit();
        page.WaitForAssertion(() => Assert.Equal("Law", rig.Sent(UniversityRig.Colleges, "name")));

        using var second = new UniversityRig();
        var path = $"{UniversityRig.Colleges}/12";
        second.Refuse(path, HttpStatusCode.Conflict, "This university already has a college with this name.");
        page = Colleges(second);
        Press(page.FindAll(".college")[1], "Rename the college").Click();
        page.Find("#college-12").Change("Engineering");
        page.FindAll(".college")[1].QuerySelector("form")!.Submit();
        page.WaitForAssertion(() => Assert.Contains("already has a college with this name", page.Text(".college .api-problem")));

        second.Answer(path, second.Sample.Colleges[1] with { Name = "Sciences" });
        page.Find("#college-12").Change("Sciences");
        page.FindAll(".college")[1].QuerySelector("form")!.Submit();
        page.WaitForAssertion(() => Assert.False(page.Has("#college-12")));
        Assert.Equal(("Sciences", 2), (second.Sent(path, "name"), second.Calls(UniversityRig.Colleges).Count));
        Assert.Equal(2, second.Calls(UniversityRig.Details).Count);
    }

    [Fact]
    public void A_college_representative_manages_only_the_majors_of_the_own_college()
    {
        using var rig = new UniversityRig(Science);

        var page = Colleges(rig);

        Assert.False(page.HasButton("Add a college"));
        var (own, other) = (page.FindAll(".college")[0], page.FindAll(".college")[1]);
        Assert.Contains("Science", own.QuerySelector("h2")!.TextContent); // the own one first
        Assert.Equal(["Add a major", "Edit", "Remove"], Buttons(own));
        Assert.Empty(Buttons(other));
        Assert.Contains("Not linked to a field", Shown.Words(other.TextContent));
    }

    [Fact]
    public void A_major_is_linked_to_a_field_and_unlinked()
    {
        using var rig = new UniversityRig(Engineering);
        const string Water = "api/colleges/11/majors/111", Computer = "api/colleges/11/majors/110";
        rig.Answer(Water, new MajorOption(111, "Water Engineering", new(9, "Civil Engineering"))).Answer(Computer, new MajorOption(110, "Computer Engineering"));
        var page = Colleges(rig);

        AngleSharp.Dom.IElement Major(string name) => Assert.Single(page.FindAll(".majors .person"), p => p.QuerySelector("strong")!.TextContent == name);
        Press(Major("Water Engineering"), "Edit").Click();
        Assert.Equal("Water Engineering", page.Find("#major-111-name").GetAttribute("value"));
        Assert.Equal(["Not linked", "Chemistry", "Civil Engineering", "Computer Engineering"], page.FindAll("#major-111-category option").Select(o => o.TextContent));
        page.Find("#major-111-category").Change("9");
        page.Find(".major-form").Submit();
        page.WaitForAssertion(() => Assert.False(page.Has(".major-form")));
        Assert.Equal(("Water Engineering", "9"), (rig.Sent(Water, "name"), rig.Sent(Water, "categoryId")));

        Press(Major("Computer Engineering"), "Edit").Click();
        page.Find("#major-110-category").Change("");
        page.Find(".major-form").Submit();
        page.WaitForAssertion(() => Assert.False(page.Has(".major-form")));
        Assert.Null(rig.Sent(Computer, "categoryId"));
        Assert.Equal(3, rig.Calls(UniversityRig.Colleges).Count); // the list is read again after each change
    }

    [Fact]
    public void Removing_a_major_asks_first_and_a_used_one_stays()
    {
        using var rig = new UniversityRig();
        const string Path = "api/colleges/12/majors/120";
        rig.Refuse(Path, HttpStatusCode.Conflict, "Students, transfers or applications use this major. Rename it instead.");
        var page = Colleges(rig);
        AngleSharp.Dom.IElement Chemistry() => page.FindAll(".college")[1].QuerySelector(".majors .person")!;

        Press(Chemistry(), "Remove").Click();
        Assert.Empty(rig.Calls(Path));
        Chemistry().QuerySelector(".confirm-yes")!.Click();
        page.WaitForAssertion(() => Assert.Contains("Rename it instead", Chemistry().TextContent));

        rig.On(Path, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        Press(Chemistry(), "Remove").Click();
        Chemistry().QuerySelector(".confirm-yes")!.Click();
        page.WaitForAssertion(() => Assert.Equal(2, rig.Calls(UniversityRig.Colleges).Count));
        Assert.DoesNotContain("Rename it instead", page.Text());
    }

    [Fact]
    public void Many_colleges_start_closed()
    {
        using var rig = new UniversityRig();
        rig.Answer(UniversityRig.Colleges, Enumerable.Range(1, 6).Select(i => rig.Sample.Colleges[0] with { Id = i }));
        var page = rig.Open<UniversityColleges>();
        page.WaitForAssertion(() => Assert.Equal(6, page.FindAll(".college").Count));
        Assert.False(page.Has(".majors"));

        page.FindAll(".college .icon-btn")[4].Click();

        Assert.Single(page.FindAll(".majors"));
        Assert.Equal("true", page.FindAll(".college .icon-btn")[4].GetAttribute("aria-expanded"));
    }

    // ---------- the home page ----------

    [Fact]
    public void The_home_page_shows_what_waits_and_the_open_challenges()
    {
        using var rig = new UniversityRig(Science);

        var page = rig.Open<UniversityDashboard>();

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".row-card").Count));
        Assert.All(["Nour Hasan", "Example University, Science", "The Pulse", "Sara Ahmad", "From Computer Engineering", "To Chemistry", "Predict pump failures"], text => Assert.Contains(text, page.Text()));
        Assert.Equal("?mine=true&status=Open&pageSize=5", Assert.Single(rig.Calls("api/challenges")).Query);
        Assert.Equal($"university/challenges/{Samples.ChallengeId}", page.FindAll(".row-card h3 a").Last().GetAttribute("href"));
    }

    [Fact]
    public void Without_work_the_home_page_says_so()
    {
        using var rig = new UniversityRig(Engineering); // the transfer waits for the other college
        rig.Answer(UniversityRig.Requests, Array.Empty<object>()).Answer("api/challenges", Samples.Page());

        var page = rig.Open<UniversityDashboard>();

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".panel-empty").Count));
        Assert.False(page.Has(".row-card"));
    }

    // ---------- both languages ----------

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_pages_is_in_the_other_language(string language)
    {
        var texts = new List<string>();
        void Read<T>(IRenderedComponent<T> page) where T : IComponent => texts.AddRange(PageRig.Texts(page.Markup));

        foreach (int? college in new int?[] { null, Engineering, Science })
        {
            using var rig = new UniversityRig(college, language);
            var s = rig.Sample;
            Read(rig.Rig.Render<UniversityLayout>());

            var home = rig.Open<UniversityDashboard>();
            home.WaitForAssertion(() => Assert.True(home.Has(".row-card")));
            Read(home);

            rig.Answer(UniversityRig.Requests, Enum.GetValues<TeamStage>().SelectMany(stage => Enum.GetValues<RepresentationStatus>().Select(status =>
                s.Request with { TeamId = Guid.NewGuid(), Stage = stage, Representation = s.Request.Representation with { Status = status } })));
            foreach (var show in new[] { "waiting", "approved", "unanswered" })
            {
                var requests = rig.OpenAt<UniversityRequests>($"university/requests?show={show}");
                requests.WaitForAssertion(() => Assert.True(requests.Has(".team-request")));
                Read(requests);
            }

            rig.Answer(UniversityRig.Transfers, Enum.GetValues<MajorTransferStatus>().Select((status, i) => s.Transfer with { Id = i, Status = status, DecidedByEmail = "x@uni.example", DecidedAt = Samples.Now }));
            var transfers = rig.OpenAt<UniversityTransfers>("university/transfers?show=all");
            transfers.WaitForAssertion(() => Assert.Equal(4, transfers.FindAll(".transfer").Count));
            Read(transfers);
            foreach (var press in new[] { s.T("رفض", "Decline"), s.T("إلغاء الطلب", "Cancel the request") })
            {
                if (transfers.HasButton(press))
                    transfers.Button(press).Click();
                Read(transfers);
                if (transfers.HasButton(s.T("رجوع", "Back")))
                    transfers.Button(s.T("رجوع", "Back")).Click();
            }

            rig.Answer(UniversityRig.Transfers, Array.Empty<object>()).Answer(UniversityRig.Students, new[] { s.Student with { JobOfferCount = 3, IsActive = false }, s.NewStudent });
            var students = Students(rig);
            Press(Row(students, s.Student.FullName), s.T("تغيير التخصص", "Change the major")).Click();
            Pick(students, s.T("كيمياء", "chem"), s.T("الكيمياء", "Chemistry"));
            Read(students);

            var colleges = Colleges(rig);
            foreach (var button in new[] { s.T("إضافة كلية", "Add a college"), s.T("إضافة تخصص", "Add a major"), s.T("تغيير اسم الكلية", "Rename the college"), s.T("تعديل", "Edit") })
            {
                if (colleges.FindAll("button").FirstOrDefault(b => Shown.Words(b.TextContent) == button) is { } found)
                    found.Click();
                Read(colleges);
            }
        }

        var english = language == LanguageState.English;
        var wrong = texts.Where(t => english ? RazorText.HasArabic(t) && t is not ("العربية" or "ع") : t.Any(char.IsAsciiLetter) && !RazorText.HasArabic(t)
            && !t.Contains('@') && t is not ("TalentBridge" or "English" or "EN")).Distinct().ToList();
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }
}
