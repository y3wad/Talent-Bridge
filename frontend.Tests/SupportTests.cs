using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.University;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>Support conversations between representatives and Admins (UC43, UC44, D120), with the live connection faked.</summary>
public class SupportTests
{
    private const string Threads = ThreadSummaryResponse.List, One = $"{Threads}/61", Messages = $"{One}/messages", Staff = "api/admin/staff";

    private static RepresentativeRig Company(string language = LanguageState.English)
    {
        var rig = new RepresentativeRig("rep@company.example", 9, language);
        rig.Rig.Client.Session.SetAccount(rig.Rig.Client.Session.Account! with { OrganizationType = OrganizationTypes.Company });
        return rig.Answer(Threads, new[] { rig.Sample.Talk, rig.Sample.OldTalk }).Answer(One, rig.Sample.Conversation);
    }

    private static AdminRig Admin()
    {
        var rig = new AdminRig();
        return rig.Answer(Threads, new[] { rig.Sample.Talk, rig.Sample.Report, rig.Sample.OldTalk }).Answer(One, rig.Sample.Conversation)
            .Answer($"{Threads}/62", new ThreadDetailResponse(rig.Sample.Report, [])).Answer(Staff, rig.Sample.Staff)
            .Answer("api/universities/1/colleges", rig.Sample.Colleges);
    }

    /// <summary>A university's representative with <see cref="Samples.Report"/>, which has one message.</summary>
    private static UniversityRig University(int? college = null)
    {
        var rig = new UniversityRig(college);
        return rig.Answer(Threads, new[] { rig.Sample.Report }).Answer($"{Threads}/62", new ThreadDetailResponse(rig.Sample.Report, [Said(rig.Sample.Question, 303, "It is another person's name.") with { ThreadId = 62 }]));
    }

    private static MessageResponse Said(MessageResponse like, int id, string text) => like with { Id = id, Body = text, SentAt = Samples.Now.AddMinutes(id - 300) };

    private static IEnumerable<string> Subjects<T>(IRenderedComponent<T> page) where T : IComponent => page.FindAll(".row-card :is(h2, h3)").Select(h => Shown.Words(h.TextContent));
    private static IEnumerable<string> Bubbles<T>(IRenderedComponent<T> page) where T : IComponent => page.FindAll(".msg:not(.waiting) .bubble p").Select(p => p.TextContent);

    private static IRenderedComponent<T> Ready<T>(IRenderedComponent<T> page, string selector) where T : IComponent
    {
        page.WaitForAssertion(() => Assert.True(page.Has(selector)));
        return page;
    }

    private static IRenderedComponent<CompanyConversation> Chat(RepresentativeRig rig) => Ready(rig.Open<CompanyConversation>(61), ".msg");
    private static IRenderedComponent<AdminConversation> Chat(AdminRig rig, int id = 61) => Ready(rig.Open<AdminConversation>(id), ".support-actions");

    /// <summary>What js/app.js does when the visitor presses Enter or the button.</summary>
    private static Task Send(IRenderedComponent<CompanyConversation> page, string text)
    {
        var chat = page.FindComponent<SupportChat>();
        return chat.InvokeAsync(() => chat.Instance.SendAsync(text));
    }

    // ---------- the list ----------

    [Fact]
    public void A_company_sees_its_open_conversations_and_finds_the_closed_ones()
    {
        using var rig = Company();
        var page = Ready(rig.Open<CompanySupport>(), ".row-card");

        Assert.Equal(["We cannot add an evaluator"], Subjects(page));
        Assert.Contains("Handled by Huda Salem", page.Text(".row-facts"));
        Assert.Contains("2 messages", page.Text(".row-facts"));
        Assert.DoesNotContain("Example Company", page.Text(".row-facts")); // it is always the own one
        Assert.Equal("company/support/61", page.Find(".row-card h2 a").GetAttribute("href"));
        Assert.DoesNotContain("Not taken yet", page.Text(".pill-tabs"));

        var closed = Ready(rig.OpenAt<CompanySupport>("company/support?show=closed"), ".row-card");
        Assert.Equal(["A question about rewards"], Subjects(closed));
    }

    [Theory]
    [InlineData("admin/support", new[] { "We cannot add an evaluator", "Wrong details" })]
    [InlineData("admin/support?show=waiting", new[] { "Wrong details" })]
    [InlineData("admin/support?search=university", new[] { "Wrong details" })] // the organization
    [InlineData("admin/support?search=sara", new[] { "Wrong details" })]        // the student
    [InlineData("admin/support?search=samer&page=9", new[] { "We cannot add an evaluator" })]
    public void An_admin_sees_all_and_finds_them_by_what_is_shown(string address, string[] subjects)
    {
        using var rig = Admin();
        var page = Ready(rig.OpenAt<AdminSupport>(address), ".row-card");

        Assert.Equal(subjects, Subjects(page));
        Assert.Equal(subjects.Contains("Wrong details"), page.Text(".row-list").Contains("Not taken yet"));
        Assert.Equal(1, rig.Rig.Services.GetService(typeof(AdminCounts)) is AdminCounts counts ? counts.Support : -1); // the number in the menu
    }

    [Fact]
    public void Without_a_conversation_the_page_says_what_it_is_for()
    {
        using var rig = Company();
        var page = Ready(rig.Answer(Threads, Array.Empty<object>()).Open<CompanySupport>(), ".empty-box");

        Assert.Contains("No conversations yet", page.Text());
        Assert.Contains("the TalentBridge team answers you here", page.Text());
    }

    [Fact]
    public void A_new_message_moves_its_conversation_to_the_top_without_a_call()
    {
        using var rig = Admin();
        var page = Ready(rig.Open<AdminSupport>(), ".row-card");

        rig.Rig.Live.Change(rig.Sample.Report with { LastMessageAt = Samples.Now, MessageCount = 2 });

        page.WaitForAssertion(() => Assert.Equal(["Wrong details", "We cannot add an evaluator"], Subjects(page)));
        Assert.Single(rig.Calls(Threads));
    }

    [Fact]
    public void A_new_or_moved_conversation_is_asked_for_because_it_may_not_be_ours()
    {
        using var rig = University(11);
        var page = Ready(rig.Open<UniversitySupport>(), ".row-card");

        rig.Answer(Threads, Array.Empty<object>()); // it went to another college
        rig.Rig.Live.Change(rig.Sample.Report with { College = rig.Sample.Science });

        page.WaitForAssertion(() => Assert.Contains("No conversations yet", page.Text()));
        Assert.Equal(2, rig.Calls(Threads).Count);

        rig.Answer(Threads, new[] { rig.Sample.Report });
        rig.Rig.Live.Change(rig.Sample.Report);
        page.WaitForAssertion(() => Assert.Equal(["Wrong details"], Subjects(page)));
    }

    [Fact]
    public void After_a_lost_connection_the_list_is_read_again_and_meanwhile_the_page_says_so()
    {
        using var rig = Company();
        var page = Ready(rig.Open<CompanySupport>(), ".row-card");
        Assert.True(rig.Rig.Live.Opened);
        Assert.False(page.Has(".support-lost"));

        rig.Rig.Live.SetLost(true);
        page.WaitForAssertion(() => Assert.Contains("The live connection was lost", page.Text(".support-lost")));
        rig.Answer(Threads, new[] { rig.Sample.Talk with { Subject = "Changed meanwhile" } });
        rig.Rig.Live.SetLost(false);
        rig.Rig.Live.Miss();

        page.WaitForAssertion(() => Assert.Equal(["Changed meanwhile"], Subjects(page)));
        Assert.False(page.Has(".support-lost"));
    }

    [Fact]
    public void The_menu_of_an_admin_counts_what_nobody_took()
    {
        using var rig = Admin();
        rig.Rig.Api.On(Threads, call => FakeApi.Json(HttpStatusCode.OK, Samples.Json(call.Query.Contains("status=Open") ? new[] { rig.Sample.Talk, rig.Sample.Report } : [])));

        var layout = rig.Rig.Render<AdminLayout>();

        layout.WaitForAssertion(() => Assert.Equal("1", layout.Find("a[href='admin/support'] .nav-count").TextContent));
    }

    // ---------- a conversation ----------

    [Fact]
    public void The_messages_are_grouped_by_day_and_name_who_wrote_them()
    {
        using var rig = Company();
        var page = Chat(rig);

        Assert.Equal(["It shows an error when we save.", "What does it say?"], Bubbles(page));
        Assert.Equal(["Friday 25 December 2026", "Saturday 26 December 2026"], page.FindAll(".chat-day").Select(d => d.TextContent));
        Assert.Equal(["You", "Huda Salem TalentBridge"], page.FindAll(".msg-who").Select(w => Shown.Words(w.QuerySelector("bdi")?.TextContent + " " + w.LastChild!.TextContent)));
        Assert.Equal("H\u200CS", page.Text(".msg-who .tile"));
        Assert.True(page.FindAll(".msg")[0].ClassList.Contains("mine"));
        Assert.False(page.Has(".support-actions")); // a company does nothing but write
        Assert.Equal([61], rig.Rig.Live.Joined);
        Assert.Contains(rig.Rig.JSInterop.Invocations, call => call.Identifier == "tb.openChat");
    }

    [Fact]
    public void What_somebody_writes_is_shown_as_text_and_never_as_html()
    {
        using var rig = Company();
        rig.Answer(One, new ThreadDetailResponse(rig.Sample.Talk, [rig.Sample.Question with { Body = "<b>bold</b><script>alert(1)</script>" }]));

        var page = Chat(rig);

        Assert.Equal(["<b>bold</b><script>alert(1)</script>"], Bubbles(page));
        Assert.False(page.Has(".bubble b") || page.Has(".bubble script"));
    }

    [Fact]
    public void A_message_that_comes_live_is_added_once()
    {
        using var rig = Company();
        var page = Chat(rig);
        var next = Said(rig.Sample.Answered, 310, "Please try again.");

        rig.Rig.Live.Say(next);
        rig.Rig.Live.Say(next);
        rig.Rig.Live.Say(next with { Id = 311, ThreadId = 77, Body = "Of another conversation" });
        rig.Rig.Live.Change(rig.Sample.Talk with { MessageCount = 3, LastMessageAt = next.SentAt });

        page.WaitForAssertion(() => Assert.Contains("3 messages", page.Text(".row-facts")));
        Assert.Equal(["It shows an error when we save.", "What does it say?", "Please try again."], Bubbles(page));
        Assert.Single(rig.Calls(One));
    }

    [Fact]
    public void When_a_message_did_not_come_through_the_conversation_is_read_again()
    {
        using var rig = Company();
        var page = Chat(rig);
        rig.Answer(One, new ThreadDetailResponse(rig.Sample.Talk with { MessageCount = 3 }, [rig.Sample.Question, rig.Sample.Answered, Said(rig.Sample.Answered, 310, "Missed")]));

        rig.Rig.Live.Change(rig.Sample.Talk with { MessageCount = 3 });

        page.WaitForAssertion(() => Assert.Contains("Missed", Bubbles(page)));
    }

    [Fact]
    public async Task A_message_is_sent_and_shown_once_although_the_hub_tells_about_it_too()
    {
        using var rig = Company();
        var page = Chat(rig);
        var sent = Said(rig.Sample.Question, 310, "The name is missing.");
        rig.On(Messages, _ => { rig.Rig.Live.Say(sent); return FakeApi.Json(HttpStatusCode.OK, Samples.Json(sent)); });

        await Send(page, "  The name is missing.\n");

        Assert.Equal("The name is missing.", rig.Sent(Messages, "body"));
        page.WaitForAssertion(() => Assert.Equal(["It shows an error when we save.", "What does it say?", "The name is missing."], Bubbles(page)));
        Assert.False(page.Has(".msg.waiting"));
        Assert.DoesNotContain(rig.Rig.JSInterop.Invocations, call => call.Identifier == "tb.giveBack");

        await Send(page, "   ");
        Assert.Single(rig.Calls(Messages));
    }

    [Fact]
    public async Task A_message_that_the_hub_brings_before_the_answer_is_not_shown_twice()
    {
        using var rig = Company();
        var page = Chat(rig);
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        rig.Rig.Api.OnAsync(Messages, (_, _) => answer.Task);
        var sent = Said(rig.Sample.Question, 310, "Hello?");

        var sending = Send(page, "Hello?");
        page.WaitForAssertion(() => Assert.True(page.Has(".msg.waiting")));
        rig.Rig.Live.Say(sent);

        page.WaitForAssertion(() => Assert.False(page.Has(".msg.waiting")));
        Assert.Equal(3, page.FindAll(".msg").Count);
        answer.SetResult(FakeApi.Json(HttpStatusCode.OK, Samples.Json(sent)));
        await sending;
        Assert.Equal(3, page.FindAll(".msg").Count);
    }

    [Fact]
    public async Task A_message_on_its_way_is_shown_at_once_and_the_next_one_waits_for_it()
    {
        using var rig = Company();
        var page = Chat(rig);
        var first = new TaskCompletionSource<HttpResponseMessage>();
        rig.Rig.Api.OnAsync(Messages, (call, _) => call.Body.Contains("one") ? first.Task : Task.FromResult(FakeApi.Json(HttpStatusCode.OK, Samples.Json(Said(rig.Sample.Question, 311, "two")))));

        var one = Send(page, "one");
        var two = Send(page, "two");

        page.WaitForAssertion(() => Assert.Equal(["one", "two"], page.FindAll(".msg.waiting .bubble p").Select(p => p.TextContent)));
        Assert.Single(rig.Calls(Messages));
        first.SetResult(FakeApi.Json(HttpStatusCode.OK, Samples.Json(Said(rig.Sample.Question, 310, "one"))));
        await Task.WhenAll(one, two);
        page.WaitForAssertion(() => Assert.Equal(["It shows an error when we save.", "What does it say?", "one", "two"], Bubbles(page)));
    }

    [Fact]
    public async Task A_refused_message_goes_back_into_the_field()
    {
        using var rig = Company();
        var page = Chat(rig);
        rig.Refuse(Messages, HttpStatusCode.Conflict, "This thread is closed. An Admin can reopen it.")
            .Answer(One, rig.Sample.Conversation with { Thread = rig.Sample.Talk with { Status = SupportThreadStatus.Closed } });

        await Send(page, "One more thing");

        page.WaitForAssertion(() => Assert.Contains("The conversation was closed", page.Text("[role=alert]")));
        Assert.Equal("One more thing", rig.Rig.JSInterop.Invocations.Single(call => call.Identifier == "tb.giveBack").Arguments[1]);
        Assert.True(page.Find(".chat-form").HasAttribute("hidden")); // closed meanwhile, and the text is still in it
        Assert.Contains("start a new one", page.Text(".chat .notice"));
    }

    [Fact]
    public async Task When_only_the_answer_got_lost_the_message_is_not_sent_twice()
    {
        using var rig = Company();
        var page = Chat(rig);
        rig.On(Messages, _ => throw new HttpRequestException("gone"))
            .Answer(One, new ThreadDetailResponse(rig.Sample.Talk with { MessageCount = 3 }, [rig.Sample.Question, rig.Sample.Answered, Said(rig.Sample.Question, 310, "Did it arrive?")]));

        await Send(page, "Did it arrive?");

        page.WaitForAssertion(() => Assert.Contains("Did it arrive?", Bubbles(page)));
        Assert.False(page.Has("[role=alert]"));
        Assert.DoesNotContain(rig.Rig.JSInterop.Invocations, call => call.Identifier == "tb.giveBack");
    }

    [Fact]
    public void One_that_moved_out_of_sight_is_gone_from_the_page()
    {
        using var rig = University(11);
        var page = Ready(rig.Open<UniversityConversation>(62), ".msg");

        rig.Refuse($"{Threads}/62", HttpStatusCode.NotFound, "Thread not found.");
        rig.Rig.Live.Change(rig.Sample.Report with { College = null, UniversityWide = true });

        page.WaitForAssertion(() => Assert.Contains("You no longer see this conversation", page.Text()));
        Assert.False(page.Has(".msg"));
    }

    [Fact]
    public void One_that_does_not_exist_is_said_so()
    {
        using var rig = Company();
        rig.Refuse(One, HttpStatusCode.NotFound, "Thread not found.");

        var page = Ready(rig.Open<CompanyConversation>(61), ".empty-box");

        Assert.Contains("This conversation was not found", page.Text());
    }

    [Fact]
    public async Task Leaving_the_page_ends_the_listening()
    {
        using var rig = Company();
        Chat(rig);

        await rig.Rig.DisposeComponentsAsync();

        Assert.Empty(rig.Rig.Live.Joined);
        Assert.True(rig.Rig.Live.IsQuiet);
    }

    // ---------- an Admin's work ----------

    [Fact]
    public void An_admin_takes_a_conversation()
    {
        using var rig = Admin();
        rig.Answer($"{Threads}/62/assign", rig.Sample.Report with { AssignedAdmin = new(1, "Huda Salem") });
        var page = Chat(rig, 62);

        page.Button("Take the conversation").Click();

        page.WaitForAssertion(() => Assert.Contains("Handled by Huda Salem", page.Text(".row-facts")));
        Assert.Null(rig.Sent($"{Threads}/62/assign", "adminId"));
        Assert.False(page.HasButton("Take the conversation"));
        Assert.Equal("Open", page.Text(".support-head .stage"));
    }

    [Fact]
    public void An_admin_gives_it_to_a_colleague_who_can_sign_in()
    {
        using var rig = Admin();
        rig.Answer($"{One}/assign", rig.Sample.Talk with { AssignedAdmin = new(2, "Omar Nabil") });
        var page = Chat(rig);
        Assert.False(page.HasButton("Take the conversation")); // it is already the own one

        page.WaitForElement(".support-actions .mini-btn");
        page.Button("Assign to a colleague").Click();
        Assert.Equal(["Choose...", "Omar Nabil"], page.FindAll("#support-colleague option").Select(o => o.TextContent)); // not the disabled one
        page.Find("#support-colleague").Change("2");
        page.Find(".support-choice").Submit();

        page.WaitForAssertion(() => Assert.Contains("Handled by Omar Nabil", page.Text(".row-facts")));
        Assert.Equal("2", rig.Sent($"{One}/assign", "adminId"));
        Assert.True(page.HasButton("Take the conversation"));
    }

    [Fact]
    public void An_admin_closes_and_reopens_and_the_typed_text_stays()
    {
        using var rig = Admin();
        rig.Answer($"{One}/close", rig.Sample.Talk with { Status = SupportThreadStatus.Closed, ClosedAt = Samples.Now }).Answer($"{One}/reopen", rig.Sample.Talk);
        var page = Chat(rig);

        page.Button("Close").Click();
        page.WaitForAssertion(() => Assert.Equal("Closed", page.Text(".support-head .stage")));
        Assert.True(page.Find(".chat-form").HasAttribute("hidden"));
        Assert.Contains("Reopen it to write in it", page.Text(".chat .notice"));
        Assert.False(page.HasButton("Assign to a colleague"));

        page.Button("Reopen it").Click();
        page.WaitForAssertion(() => Assert.False(page.Find(".chat-form").HasAttribute("hidden")));
        Assert.Single(rig.Rig.JSInterop.Invocations, call => call.Identifier == "tb.openChat"); // the same field all the time
    }

    [Fact]
    public void An_admin_moves_a_universitys_conversation_and_a_companys_has_no_place()
    {
        using var rig = Admin();
        rig.Answer($"{Threads}/62/scope", rig.Sample.Report with { College = rig.Sample.Science });
        var page = Chat(rig, 62);

        page.Button("Move").Click();
        page.WaitForAssertion(() => Assert.Equal(["The whole university", "Engineering", "Science"], page.FindAll("#support-place option").Select(o => o.TextContent)));
        Assert.True(page.Find(".support-choice button[type=submit]").HasAttribute("disabled")); // it is there already
        page.Find("#support-place").Change("12");
        page.Find(".support-choice").Submit();

        page.WaitForAssertion(() => Assert.Contains("Science", page.Text(".row-facts")));
        Assert.Equal("12", rig.Sent($"{Threads}/62/scope", "collegeId"));
        Assert.Equal(["admin/organizations/1", $"admin/organizations/1/students?search={Uri.EscapeDataString(Samples.Me)}"], page.FindAll(".row-facts a").Select(a => a.GetAttribute("href")));

        Assert.False(Chat(rig).HasButton("Move"));
    }

    // ---------- a university ----------

    [Fact]
    public void A_colleges_representative_can_only_hand_it_over_and_loses_it()
    {
        using var rig = University(11);
        rig.Answer($"{Threads}/62/scope", rig.Sample.Report with { College = null, UniversityWide = true });
        var page = Ready(rig.Open<UniversityConversation>(62), ".support-actions");
        Assert.False(page.HasButton("Move"));

        page.Button("Transfer to the whole university").Click();
        Assert.Empty(rig.Calls($"{Threads}/62/scope"));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Equal("university/support?moved=1", rig.Address));
        Assert.Null(rig.Sent($"{Threads}/62/scope", "collegeId"));
        var list = rig.OpenAt<UniversitySupport>("university/support?moved=1");
        Assert.Contains("now belongs to the whole university", list.Text("[role=status]"));
    }

    [Fact]
    public void The_lead_moves_it_to_the_whole_university_and_still_sees_it()
    {
        using var rig = University();
        rig.Answer($"{Threads}/62/scope", rig.Sample.Report with { College = null, UniversityWide = true });
        var page = Ready(rig.Open<UniversityConversation>(62), ".support-actions");
        Assert.False(page.HasButton("Transfer to the whole university"));

        page.Button("Move").Click();
        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll("#support-place option").Count));
        page.Find("#support-place").Change("");
        page.Find(".support-choice").Submit();

        page.WaitForAssertion(() => Assert.Contains("The whole university", page.Text(".row-facts")));
        Assert.Equal($"university/students?search={Uri.EscapeDataString(Samples.Me)}", page.Find(".row-facts a").GetAttribute("href"));
    }

    // ---------- a new one ----------

    private static void Fill<T>(IRenderedComponent<T> page, string subject = " Wrong details ", string text = " Please look at this. ") where T : IComponent
    {
        page.Find("#n-subject").Change(subject);
        page.Find("#n-text").Change(text);
        page.Find("form.offer-form").Submit();
    }

    private static HttpResponseMessage Started(ThreadSummaryResponse thread) => FakeApi.Json(HttpStatusCode.Created, Samples.Json(new ThreadDetailResponse(thread, [])));

    [Fact]
    public void A_company_writes_a_subject_and_a_message()
    {
        using var rig = Company();
        rig.On(Threads, _ => Started(rig.Sample.Talk));
        var page = rig.Open<CompanyNewConversation>();
        Assert.False(page.Has("#n-student") || page.Has("#n-place") || page.Has("#n-organization"));

        Fill(page, text: "   ");
        Assert.Equal("true", page.Find("#n-text").GetAttribute("aria-invalid"));
        Assert.Empty(rig.Calls(Threads));

        Fill(page);
        page.WaitForAssertion(() => Assert.Equal("company/support/61", rig.Address));
        Assert.Equal(("Wrong details", "Please look at this.", null), (rig.Sent(Threads, "subject"), rig.Sent(Threads, "body"), rig.Sent(Threads, "representativeId")));
    }

    [Fact]
    public void A_refused_conversation_says_why_and_keeps_the_text()
    {
        using var rig = University(11);
        rig.Refuse(Threads, HttpStatusCode.NotFound, "No student of this college has that email.");
        var page = rig.OpenAt<UniversityNewConversation>("university/support/new?student=x%40uni.example");

        Fill(page);

        page.WaitForAssertion(() => Assert.Contains("No student of this college has that email.", page.Text("[role=alert]")));
        Assert.Equal(" Please look at this. ", page.Find("#n-text").GetAttribute("value"));
        Assert.Equal("university/support/new?student=x%40uni.example", rig.Address);
    }

    [Fact]
    public void A_report_about_a_student_leaves_the_place_to_the_student()
    {
        using var rig = University(11);
        rig.On(Threads, _ => Started(rig.Sample.Report));
        var page = rig.OpenAt<UniversityNewConversation>($"university/support/new?student={Uri.EscapeDataString(Samples.Me)}");
        Assert.Equal(Samples.Me, page.Find("#n-student").GetAttribute("value"));
        Assert.False(page.Has("#n-place"));

        Fill(page);

        page.WaitForAssertion(() => Assert.Equal("university/support/62", rig.Address));
        Assert.Equal((Samples.Me, null, "False"), (rig.Sent(Threads, "reportedStudentEmail"), rig.Sent(Threads, "collegeId"), rig.Sent(Threads, "universityWide")));
    }

    [Fact]
    public void A_college_that_writes_for_the_whole_university_is_told_that_it_will_not_see_it()
    {
        using var rig = University(11);
        rig.On(Threads, _ => Started(rig.Sample.Report with { College = null, UniversityWide = true }));
        var page = rig.Open<UniversityNewConversation>();
        Assert.Equal(["Engineering", "The whole university"], page.FindAll("#n-place option").Select(o => o.TextContent));

        page.Find("#n-place").Change("all");
        Assert.Contains("You will not see it after you send it.", page.Text("#n-place-hint"));
        Fill(page);

        page.WaitForAssertion(() => Assert.Equal("university/support?moved=1", rig.Address));
        Assert.Equal("True", rig.Sent(Threads, "universityWide"));
    }

    [Fact]
    public void The_lead_chooses_a_college()
    {
        using var rig = University();
        rig.On(Threads, _ => Started(rig.Sample.Report));
        var page = rig.Open<UniversityNewConversation>();
        page.WaitForAssertion(() => Assert.Equal(["The whole university", "Engineering", "Science"], page.FindAll("#n-place option").Select(o => o.TextContent)));

        page.Find("#n-place").Change("12");
        Fill(page);

        page.WaitForAssertion(() => Assert.Equal("university/support/62", rig.Address));
        Assert.Equal(("12", "False"), (rig.Sent(Threads, "collegeId"), rig.Sent(Threads, "universityWide")));
    }

    [Fact]
    public void An_admin_writes_to_the_representative_in_the_address()
    {
        using var rig = Admin();
        rig.Answer("api/organizations/1", rig.Sample.UniversityDetails with { Representatives = [.. rig.Sample.UniversityDetails.Representatives.Select(r => r with { IsActive = true })] })
            .On(Threads, _ => Started(rig.Sample.Report));
        var page = Ready(rig.OpenAt<AdminNewConversation>("admin/support/new?organization=1&representative=23"), "#n-place");
        Assert.Equal("Example University", page.Find("#n-organization").GetAttribute("value"));
        Assert.Equal(["Engineering", "The whole university"], page.FindAll("#n-place option").Select(o => o.TextContent)); // as if that representative wrote

        page.Find("#n-representative").Change("22"); // the lead
        Assert.Equal(["The whole university", "Engineering", "Science"], page.FindAll("#n-place option").Select(o => o.TextContent));
        Fill(page);

        page.WaitForAssertion(() => Assert.Equal("admin/support/62", rig.Address));
        Assert.Equal("22", rig.Sent(Threads, "representativeId"));
    }

    [Fact]
    public void An_admin_finds_a_company_and_its_only_representative_is_chosen()
    {
        using var rig = Admin();
        rig.Answer("api/organizations", new[] { rig.Sample.CompanyDetails.Organization }).Answer("api/organizations/9", rig.Sample.CompanyDetails).On(Threads, _ => Started(rig.Sample.Talk));
        var page = rig.Open<AdminNewConversation>();

        page.Find("#n-organization").Input("exam");
        page.WaitForElement("[role=option]", TimeSpan.FromSeconds(5)).MouseDown();
        page.WaitForAssertion(() => Assert.Equal("21", page.Find("#n-representative").GetAttribute("value")));
        Assert.False(page.Has("#n-place")); // a company has no colleges
        Fill(page);

        page.WaitForAssertion(() => Assert.Equal("admin/support/61", rig.Address));
        Assert.Equal("21", rig.Sent(Threads, "representativeId"));
    }

    // ---------- the ways to it ----------

    [Fact]
    public void A_university_reports_a_student_from_the_list_of_students_and_an_admin_does_not()
    {
        using var rig = University(11);
        var page = Ready(rig.Open<UniversityStudents>(), ".student");
        Assert.Equal($"university/support/new?student={Uri.EscapeDataString(Samples.Me)}", page.Find(".student a").GetAttribute("href"));

        using var admin = Admin();
        admin.Answer(UniversityRig.Students, new[] { admin.Sample.Student }).Answer(UniversityRig.Transfers, Array.Empty<object>()).Answer("api/organizations/1", admin.Sample.UniversityDetails);
        Assert.False(Ready(admin.Open<AdminStudents>(1), ".student").Has(".student a"));
    }

    [Fact]
    public void An_admin_writes_to_a_representative_from_the_organization()
    {
        using var rig = Admin();
        rig.Answer("api/organizations/1", rig.Sample.UniversityDetails);
        var page = Ready(rig.Open<AdminOrganization>(1), ".person");

        Assert.Equal(["admin/support/new?organization=1&representative=22"], // the other one cannot sign in
            page.FindAll(".person a").Select(a => a.GetAttribute("href")).Where(h => h!.Contains("support")));
    }

    [Theory]
    [InlineData(typeof(CompanyLayout), "company/support")]
    [InlineData(typeof(UniversityLayout), "university/support")]
    public async Task The_menus_have_the_page(Type layout, string address)
    {
        await using var rig = new PageRig(LanguageState.English);
        Assert.Contains($"href=\"{address}\"", await rig.DrawLayoutAsync(layout));
    }
}
