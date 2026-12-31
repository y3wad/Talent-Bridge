using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components.Layout;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.Evaluator;
using TalentBridge.Components.Pages.Student;
using TalentBridge.Components.Pages.University;
using TalentBridge.Components.Shared;
using TalentBridge.Data;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The bell in the top bar and the list of notifications (D104).</summary>
public class NotificationsTests
{
    private const string List = NotificationResponse.List, Unread = UnreadNotificationsResponse.Path, ReadAll = UnreadNotificationsResponse.ReadPath;

    private static PagedResponse<NotificationResponse> Page(params NotificationResponse[] items) => new(items, items.Length, 1, 20);
    private static object Count(int unread) => new { unread };
    private static string[] Lines<T>(IRenderedComponent<T> page) where T : IComponent => [.. page.FindAll(".n-text").Select(n => Shown.Words(n.TextContent))];
    private static string? Number<T>(IRenderedComponent<T> page) where T : IComponent => page.FindAll(".bell-count").SingleOrDefault()?.TextContent;

    // ---------- the texts ----------

    public static TheoryData<NotificationKind> Kinds() => new(Enum.GetValues<NotificationKind>());

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_has_a_text_in_both_languages_a_picture_and_a_page(NotificationKind kind)
    {
        var look = NotificationTexts.Of(kind);
        var note = new Samples(LanguageState.English).Note(kind: kind);

        Assert.True(RazorText.HasArabic(look.Arabic));
        Assert.False(RazorText.HasArabic(look.English));
        Assert.Contains($"id=\"{look.Icon}\"", File.ReadAllText(Path.Combine(RazorText.Frontend, "wwwroot", "icons.svg")));
        // Both languages say the same names, and the title always, except about the reader's own pictures (D124)
        var own = kind is NotificationKind.PhotoRemoved or NotificationKind.BackgroundRemoved;
        Assert.All([look.Arabic, look.English], text => Assert.Equal(!own, text.Contains("{title}")));
        Assert.Equal(look.Arabic.Contains("{name}"), look.English.Contains("{name}"));
        Assert.All([true, false], english => Assert.DoesNotContain("{", string.Concat(NotificationTexts.Parts(note, english).Select(p => p.Text))));
    }

    /// <summary>For each kind the accounts that get it, and where it leads them: always a page that exists.</summary>
    [Theory]
    [InlineData(NotificationKind.TeamInvitation, "Student", "challenges/ID")]
    [InlineData(NotificationKind.InvitationAccepted, "Student", "team/ID")]
    [InlineData(NotificationKind.InvitationDeclined, "Student", "team/ID")]
    [InlineData(NotificationKind.RepresentationApproved, "Student", "team/ID")]
    [InlineData(NotificationKind.RepresentationDeclined, "Student", "team/ID")]
    [InlineData(NotificationKind.SubmissionWon, "Student", "team/ID/solution")]
    [InlineData(NotificationKind.SubmissionNotSelected, "Student", "team/ID/solution")]
    [InlineData(NotificationKind.SubmissionRejected, "Student", "team/ID/solution")]
    [InlineData(NotificationKind.JobOffer, "Student", "offers")]
    [InlineData(NotificationKind.JobOfferWithdrawn, "Student", "offers")]
    [InlineData(NotificationKind.MajorChanged, "Student", "profile")]
    [InlineData(NotificationKind.MajorChangeDeclined, "Student", "profile")]
    [InlineData(NotificationKind.ChallengeOpened, "Company", "company/challenges/ID")]
    [InlineData(NotificationKind.ChallengeBlocked, "University", "university/challenges/ID")]
    [InlineData(NotificationKind.ChallengeOpened, "Evaluator", "evaluator/challenges/ID")]
    [InlineData(NotificationKind.SolutionsToScore, "Evaluator", "evaluator/challenges/ID")]
    [InlineData(NotificationKind.JobOfferAccepted, "Company", "company/offers")]
    [InlineData(NotificationKind.JobOfferDeclined, "Evaluator", "evaluator/offers")]
    [InlineData(NotificationKind.RepresentationRequested, "University", "university/requests")]
    [InlineData(NotificationKind.MajorChangeRequested, "University", "university/transfers")]
    [InlineData(NotificationKind.ChallengeClosedByAdmin, "Company", "company/challenges/ID")]
    [InlineData(NotificationKind.ChallengeClosedByAdmin, "University", "university/challenges/ID")]
    [InlineData(NotificationKind.ChallengeClosedByAdmin, "Evaluator", "evaluator/challenges/ID")]
    [InlineData(NotificationKind.ChallengeWithdrawnByAdmin, "Company", "company/challenges/ID")]
    [InlineData(NotificationKind.ChallengeWithdrawnByAdmin, "Evaluator", "evaluator/challenges/ID")]
    [InlineData(NotificationKind.CollaborationClosed, "University", "university/collaborations/ID")]
    [InlineData(NotificationKind.PhotoRemoved, "Student", "profile#pictures")]
    [InlineData(NotificationKind.PhotoRemoved, "Company", "company/profile#pictures")]
    [InlineData(NotificationKind.BackgroundRemoved, "University", "university/profile#pictures")]
    [InlineData(NotificationKind.BackgroundRemoved, "Evaluator", "evaluator/profile#pictures")]
    public void Each_leads_to_the_page_it_is_about(NotificationKind kind, string reader, string address)
    {
        var account = new AccountInfo("a@x.example", reader is "Company" or "University" ? Roles.Representative : reader, null, 1, "X", reader == "University" ? reader : "Company", false, null, null);
        var id = Samples.TeamId.ToString();

        var found = NotificationTexts.AddressOf(new Samples(LanguageState.English).Note(kind: kind), account);

        Assert.Equal(address.Replace("ID", id), found);
        var pages = typeof(LanguageState).Assembly.GetTypes().SelectMany(t => t.GetCustomAttributes(typeof(RouteAttribute), false)).Cast<RouteAttribute>().Select(r => r.Template);
        Assert.Contains("/" + address.Split('#')[0].Replace("ID", "{Id:guid}"), pages);
    }

    // ---------- the bell ----------

    [Fact]
    public void Every_role_with_notifications_has_the_bell_and_an_admin_has_none()
    {
        static void Look<TRig, TLayout>(TRig rig, string? address) where TRig : SignedInRig<TRig> where TLayout : IComponent
        {
            using (rig)
            {
                var layout = rig.Answer(Unread, Count(3)).Rig.Render<TLayout>();
                if (address is null)
                {
                    Assert.False(layout.Has(".bell"));
                    Assert.Empty(rig.Calls(Unread));
                    return;
                }
                layout.WaitForAssertion(() => Assert.Equal("3", Number(layout)));
                Assert.Equal((address, "Notifications: 3 unread"), (layout.Find(".bell").GetAttribute("href"), layout.Find(".bell").GetAttribute("aria-label")));
            }
        }
        Look<StudentRig, AppLayout>(new(), "notifications");
        Look<CompanyRig, CompanyLayout>(new(), "company/notifications");
        Look<UniversityRig, UniversityLayout>(new(), "university/notifications");
        Look<EvaluatorRig, EvaluatorLayout>(new(), "evaluator/notifications");
        Look<AdminRig, AdminLayout>(new(), null);
    }

    [Fact]
    public void The_bell_asks_again_every_minute_and_keeps_its_number_without_an_answer()
    {
        using var rig = new StudentRig();
        var bell = rig.Answer(Unread, Count(0)).Rig.Render<NotificationBell>(p => p.Add(b => b.Href, "notifications"));
        Assert.Equal((null, "Notifications"), (Number(bell), bell.Find(".bell").GetAttribute("aria-label")));

        rig.Answer(Unread, Count(120));
        rig.Rig.Client.Time.Advance(TimeSpan.FromSeconds(59));
        Assert.Single(rig.Calls(Unread));
        rig.Rig.Client.Time.Advance(TimeSpan.FromSeconds(1));
        bell.WaitForAssertion(() => Assert.Equal("99+", Number(bell)));

        rig.Refuse(Unread, HttpStatusCode.InternalServerError, "Error");
        rig.Rig.Client.Time.Advance(NotificationBell.Every);
        bell.WaitForAssertion(() => Assert.Equal(3, rig.Calls(Unread).Count));
        Assert.Equal("99+", Number(bell));
    }

    [Fact]
    public async Task The_next_account_of_the_tab_starts_without_the_number_of_the_last_one()
    {
        using var rig = new StudentRig();
        var bell = rig.Answer(Unread, Count(4)).Rig.Render<NotificationBell>(p => p.Add(b => b.Href, "notifications"));
        bell.WaitForAssertion(() => Assert.Equal("4", Number(bell)));

        rig.Refuse(Unread, HttpStatusCode.InternalServerError, "Error");
        await rig.Rig.Client.SignInAsync(expiresIn: TimeSpan.FromHours(8), name: "Laith", email: Samples.Friend, role: "Student");

        bell.WaitForAssertion(() => Assert.Null(Number(bell)));
        Assert.Equal(2, rig.Calls(Unread).Count); // asked for the new account at once
    }

    // ---------- the list ----------

    [Fact]
    public void The_list_is_in_days_and_each_line_says_what_happened()
    {
        using var rig = new StudentRig();
        var s = rig.Sample;
        rig.Answer(Unread, Count(1)).Answer(List, Page(
            s.Note(93),
            s.Note(92, NotificationKind.TeamInvitation, read: true, at: Samples.Now.AddDays(-1)),
            s.Note(91, NotificationKind.JobOffer, read: true, at: Samples.Now.AddDays(-6)) with { Title = "مهندسة بيانات", Name = "Nabd" }));

        var page = rig.Open<Notifications>();

        page.WaitForAssertion(() => Assert.Equal(["Today", "Yesterday", "Sunday 20 December 2026"], page.FindAll(".n-group h2").Select(h => h.TextContent)));
        Assert.Equal([$"Your team {s.Team.Name} won the challenge {s.Challenge.Title}. Congratulations!",
            $"The team {s.Team.Name} invites you to join it in the challenge {s.Challenge.Title}.", "Nabd sent you a job offer: مهندسة بيانات."], Lines(page));
        Assert.Equal(["Nabd", "مهندسة بيانات"], page.FindAll(".notif")[2].QuerySelectorAll("bdi").Select(b => b.TextContent)); // each keeps its direction
        Assert.Equal([true, false, false], page.FindAll(".notif").Select(n => n.ClassList.Contains("unread")));
        Assert.Equal([$"team/{Samples.TeamId}/solution", $"challenges/{Samples.TeamId}", "offers"], page.FindAll(".notif").Select(n => n.GetAttribute("href")));
        Assert.Equal("?page=1&pageSize=20", Assert.Single(rig.Calls(List)).Query);
    }

    [Fact]
    public void Opening_one_marks_it_as_read_and_the_bell_follows()
    {
        using var rig = new StudentRig();
        rig.Answer(Unread, Count(2)).Answer(List, Page(rig.Sample.Note(93), rig.Sample.Note(92, read: true))).Answer("api/notifications/93/read", Count(1));
        var bell = rig.Rig.Render<NotificationBell>(p => p.Add(b => b.Href, "notifications"));
        var page = rig.Open<Notifications>();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".notif").Count));

        page.FindAll(".notif")[0].Click();
        page.FindAll(".notif")[1].Click();

        bell.WaitForAssertion(() => Assert.Equal("1", Number(bell)));
        page.WaitForAssertion(() => Assert.False(page.Has(".notif.unread")));
        page.FindAll(".notif")[0].Click(); // read already
        Assert.Single(rig.Calls("api/notifications/93/read"));
        Assert.Empty(rig.Calls("api/notifications/92/read"));
    }

    [Fact]
    public void Everything_is_marked_as_read_up_to_the_newest_one_that_is_shown()
    {
        using var rig = new StudentRig(LanguageState.Arabic);
        rig.Answer(Unread, Count(2)).Answer(List, Page(rig.Sample.Note(93), rig.Sample.Note(92)));
        var bell = rig.Rig.Render<NotificationBell>(p => p.Add(b => b.Href, "notifications"));
        var page = rig.Open<Notifications>();
        page.WaitForAssertion(() => Assert.True(page.HasButton("تحديد الكل كمقروء")));

        rig.Refuse(ReadAll, HttpStatusCode.InternalServerError, "Error");
        page.Button("تحديد الكل كمقروء").Click();
        page.WaitForAssertion(() => Assert.True(page.Has(".api-problem")));

        rig.Answer(ReadAll, Count(0)).Answer(List, Page(rig.Sample.Note(93, read: true), rig.Sample.Note(92, read: true)));
        page.Button("تحديد الكل كمقروء").Click();

        page.WaitForAssertion(() => Assert.False(page.Has(".notif.unread") || page.Has(".api-problem") || page.HasButton("تحديد الكل كمقروء")));
        Assert.Equal("93", rig.Sent(ReadAll, "upToId"));
        Assert.Null(Number(bell));
    }

    [Fact]
    public void A_new_notification_appears_in_the_open_list()
    {
        using var rig = new StudentRig();
        rig.Answer(Unread, Count(0)).Answer(List, Page());
        rig.Rig.Render<NotificationBell>(p => p.Add(b => b.Href, "notifications"));
        var page = rig.Open<Notifications>();
        page.WaitForAssertion(() => Assert.Contains("No notifications yet", page.Text(".empty-box")));

        rig.Answer(Unread, Count(1)).Answer(List, Page(rig.Sample.Note()));
        rig.Rig.Client.Time.Advance(NotificationBell.Every);

        page.WaitForAssertion(() => Assert.True(page.Has(".notif.unread")));
    }

    [Theory]
    [InlineData("notifications?show=unread", "?unread=true&page=1&pageSize=20")]
    [InlineData("notifications?show=unread&page=2", "?unread=true&page=2&pageSize=20")]
    [InlineData("notifications?show=nonsense&page=-4", "?page=1&pageSize=20")]
    public void The_address_says_what_is_shown(string address, string asked)
    {
        using var rig = new StudentRig();
        rig.Answer(Unread, Count(0)).Answer(List, new PagedResponse<NotificationResponse>([rig.Sample.Note()], 45, 1, 20));

        var page = rig.OpenAt<Notifications>(address);

        page.WaitForAssertion(() => Assert.True(page.Has(".notif")));
        Assert.Equal(asked, Assert.Single(rig.Calls(List)).Query);
        Assert.Contains("of 3", page.Text(".pager"));
        Assert.Equal(asked.Contains("unread") ? "Unread" : "All", page.Text(".pill-tabs .on"));
        Assert.False(page.HasButton("Mark all as read")); // nothing is unread
    }

    [Fact]
    public void A_page_of_the_list_whose_lines_were_read_since_goes_back_to_the_first()
    {
        using var rig = new StudentRig();
        rig.On(List, r => FakeApi.Json(HttpStatusCode.OK, Samples.Json(r.Query.Contains("page=2") ? new PagedResponse<NotificationResponse>([], 20, 2, 20) : Page(rig.Sample.Note()))));

        var page = rig.OpenAt<Notifications>("notifications?show=unread&page=2");

        page.WaitForAssertion(() => Assert.Equal("notifications?show=unread", rig.Address));
    }

    [Fact]
    public void Every_role_reads_what_appears_here_and_a_failed_list_can_be_asked_for_again()
    {
        static void Empty<TRig, TPage>(TRig rig, string text) where TRig : SignedInRig<TRig> where TPage : IComponent
        {
            using (rig)
            {
                var page = rig.Refuse(List, HttpStatusCode.InternalServerError, "Error").Open<TPage>();
                page.WaitForAssertion(() => Assert.True(page.Has(".loading-failed")));
                rig.Answer(List, Page());
                page.Find(".loading-failed button").Click();
                page.WaitForAssertion(() => Assert.Contains(text, page.Text(".empty-box")));
            }
        }
        Empty<StudentRig, Notifications>(new(), "Invitations to teams");
        Empty<CompanyRig, CompanyNotifications>(new(), "answers to your offers");
        Empty<UniversityRig, UniversityNotifications>(new(), "Requests from teams");
        Empty<EvaluatorRig, EvaluatorNotifications>(new(), "Solutions waiting for your score");
    }
}
