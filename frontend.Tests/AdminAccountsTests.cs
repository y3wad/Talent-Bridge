using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The Admin's list of all accounts, with its filters and what may be done with an account (D106).</summary>
public class AdminAccountsTests
{
    private const string Accounts = "api/admin/accounts";
    private const string Sara = "sara+x@uni.example", OfSara = $"{Accounts}/sara%2Bx%40uni.example";

    private static AccountSummaryResponse[] Everybody(Samples s) =>
    [
        new(Sara, "Student", s.T("سارة أحمد", "Sara Ahmad"), s.University, true, true, Samples.Now.AddDays(-3), Samples.Now.AddHours(-2)),
        new("rep@company.example", "Representative", s.T("ليث منصور", "Laith Mansour"), s.Company, false, false, Samples.Now.AddDays(-20), null),
        new("eva@company.example", "Evaluator", s.T("ديمة خالد", "Dima Khaled"), s.Company, true, false, Samples.Now.AddDays(-30), Samples.Now.AddDays(-9)),
        new(Samples.Admin, "Admin", s.T("هدى سالم", "Huda Salem"), null, true, true, Samples.Now.AddDays(-90), Samples.Now),
    ];

    private static PagedResponse<AccountSummaryResponse> Page(params AccountSummaryResponse[] accounts) => new(accounts, accounts.Length, 1, 50);

    private static AdminRig Rig(string language = LanguageState.English)
    {
        var rig = new AdminRig(language);
        return rig.Answer(Accounts, Page(Everybody(rig.Sample))).Answer("api/organizations", new[] { rig.Sample.CompanyDetails.Organization })
            .Answer("api/organizations/9", rig.Sample.CompanyDetails);
    }

    private static IRenderedComponent<AdminUsers> Open(AdminRig rig, string query = "")
    {
        var page = rig.OpenAt<AdminUsers>("admin/users" + query);
        page.WaitForAssertion(() => Assert.True(page.Has(".person") || page.Has(".empty-box")));
        return page;
    }

    /// <summary>The button in the first row that has it.</summary>
    private static AngleSharp.Dom.IElement First(IRenderedComponent<AdminUsers> page, string text) =>
        page.FindAll(".person button").First(b => Shown.Words(b.TextContent) == text);

    /// <summary>What the API was asked for last, without the page.</summary>
    private static string Asked(AdminRig rig) => Uri.UnescapeDataString(rig.Calls(Accounts).Last().Query.TrimStart('?')).Replace("&page=1", "").Replace("page=1", "");

    [Fact]
    public void Each_account_shows_who_it_is_and_what_state_it_is_in()
    {
        using var rig = Rig();
        var page = Open(rig);

        Assert.Equal("4 accounts", page.Text(".found"));
        var rows = page.FindAll(".person").Select(r => Shown.Words(r.TextContent)).ToArray();
        Assert.All(["Sara Ahmad", Sara, "Student", "Example University", "Created 23 December 2026", "Last sign-in: 26 December 2026", "Two-step verification on"], text => Assert.Contains(text, rows[0]));
        Assert.All(["Laith Mansour", "Representative", "Example Company", "Disabled", "No sign-in on record", "Two-step verification off"], text => Assert.Contains(text, rows[1]));
        Assert.All(["Dima Khaled", "Evaluator", "Last sign-in: 17 December 2026"], text => Assert.Contains(text, rows[2]));
        Assert.All(["Huda Salem", "Platform admin", "You"], text => Assert.Contains(text, rows[3]));
        Assert.Equal(["admin/organizations/1", "admin/organizations/9", "admin/organizations/9"], page.FindAll(".row-facts a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public void Each_row_offers_only_what_fits_its_account()
    {
        using var rig = Rig();
        var page = Open(rig);

        string[] Buttons(int row) => [.. page.FindAll(".person")[row].QuerySelectorAll("button").Select(b => Shown.Words(b.TextContent))];
        Assert.Equal(["Disable", "Two-step verification", "Archive", "Delete permanently"], Buttons(0));
        Assert.Equal(["Enable", "Archive", "Delete permanently"], Buttons(1)); // two-factor is off: nothing to reset
        Assert.Equal(["Disable", "Archive", "Delete permanently"], Buttons(2));
        Assert.Empty(Buttons(3)); // nobody locks themselves out
    }

    [Fact]
    public void Disabling_and_enabling_reads_the_list_again_and_keeps_it_on_the_page_meanwhile()
    {
        using var rig = Rig();
        rig.Answer($"{OfSara}/disable", new AccountStatusResponse(Sara, "Student", false));
        var page = Open(rig);

        page.Find(".person .mini-btn.danger").Click();
        Assert.Empty(rig.Calls($"{OfSara}/disable")); // first the question
        var everybody = Everybody(rig.Sample);
        rig.Answer(Accounts, Page([everybody[0] with { IsActive = false }, .. everybody[1..]]));
        page.Find(".person .confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("Disabled", page.Text(".person")));
        Assert.Equal((1, 2), (rig.Calls($"{OfSara}/disable").Count, rig.Calls(Accounts).Count));
        Assert.True(page.HasButton("Enable"));
    }

    [Fact]
    public void After_a_reset_the_row_says_so_and_offers_no_second_one()
    {
        using var rig = Rig();
        rig.On($"{OfSara}/2fa/reset", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var page = Open(rig);
        Assert.Contains("make sure you know who is asking", page.Text(".small-note"));

        page.Button("Two-step verification").Click();
        Assert.Contains("Reset two-step verification for this account?", page.Text(".confirm-box"));
        var everybody = Everybody(rig.Sample);
        rig.Answer(Accounts, Page([everybody[0] with { TwoFactorEnabled = false }, .. everybody[1..]]));
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("Two-step verification off", page.Text(".person")));
        Assert.Contains("Two-step verification is reset", page.Text(".person .notice"));
        Assert.False(page.HasButton("Two-step verification"));
        Assert.Single(rig.Calls($"{OfSara}/2fa/reset"));
    }

    [Fact]
    public void A_refused_change_says_why_in_the_row()
    {
        using var rig = Rig(LanguageState.Arabic);
        rig.Refuse($"{OfSara}/disable", HttpStatusCode.NotFound, "Account not found.");
        var page = Open(rig);

        page.Find(".person .mini-btn.danger").Click();
        page.Find(".person .confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("لا يوجد حساب بهذا البريد.", page.Text(".person .api-problem")));
        Assert.Single(rig.Calls(Accounts));
    }

    // ---------- archive, restore and delete (D130) ----------

    private static AccountSummaryResponse Gone(Samples s) => Everybody(s)[0] with { IsActive = false, ArchivedAt = Samples.Now.AddDays(-1) };

    [Fact]
    public void Archiving_asks_first_and_then_says_where_the_account_is_now()
    {
        using var rig = Rig();
        rig.Answer($"{OfSara}/archive", new AccountStatusResponse(Sara, "Student", false, true));
        var page = Open(rig);

        First(page, "Archive").Click();
        Assert.Contains("You can restore it later.", page.Text(".person .confirm-box"));
        Assert.Empty(rig.Calls($"{OfSara}/archive"));
        rig.Answer(Accounts, Page(Everybody(rig.Sample)[1..]));
        page.Find(".person .confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".person").Count));
        Assert.Contains("The account of Sara Ahmad is archived and signed out everywhere.", page.Text("main > .notice[role=status]"));
        Assert.Equal("admin/users?state=archived", page.Find("main > .notice a").GetAttribute("href"));
        Assert.Contains(rig.Rig.JSInterop.Invocations, call => call.Identifier == "Blazor._internal.domWrapper.focus"); // the pressed button is gone
        Assert.Equal((1, HttpMethod.Post), (rig.Calls($"{OfSara}/archive").Count, rig.Calls($"{OfSara}/archive")[0].Method));

        rig.Answer(Accounts, Page(Gone(rig.Sample)));
        rig.Nav.NavigateTo("admin/users?state=archived");
        page.WaitForAssertion(() => Assert.Contains("Archived 25 December 2026", page.Text(".person")));
        Assert.False(page.Has("main > .notice")); // it was about the list before
    }

    [Fact]
    public void An_archived_account_can_only_be_restored_or_deleted()
    {
        using var rig = Rig();
        rig.Answer(Accounts, Page(Gone(rig.Sample))).Answer($"{OfSara}/restore", new AccountStatusResponse(Sara, "Student", true));
        var page = Open(rig, "?state=archived");

        Assert.Equal(["Restore", "Delete permanently"], page.FindAll(".person button").Select(b => Shown.Words(b.TextContent)));
        Assert.Equal("Archived", page.Text(".person .stage"));
        Assert.Contains("pictures of university IDs: those are deleted 30 days after the decision", page.Text(".small-note"));
        rig.Answer(Accounts, Page());
        page.Button("Restore").Click();

        page.WaitForAssertion(() => Assert.True(page.Has(".empty-box")));
        Assert.Contains("The account of Sara Ahmad is restored.", page.Text("main > .notice"));
        Assert.Equal("archived=true", Asked(rig));
    }

    [Fact]
    public void Deleting_says_that_it_is_final_and_wants_the_email_typed()
    {
        using var rig = Rig();
        rig.On(OfSara, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var page = Open(rig);

        First(page, "Delete permanently").Click();
        var box = page.Text(".delete-account");
        Assert.All(["This cannot be undone.", "only when its owner asked for it", "Kept, with the name", "14 days", Sara], text => Assert.Contains(text, box));
        page.Find(".delete-account").Submit();
        Assert.Contains("This is not the account's email address.", page.Text(".delete-account .field-problem"));
        page.Find(".delete-account input").Change("sara@uni.example");
        page.Find(".delete-account").Submit();
        Assert.Empty(rig.Calls(OfSara)); // nearly right is not right

        page.Find(".delete-account input").Change(" SARA+x@uni.example ");
        rig.Answer(Accounts, Page(Everybody(rig.Sample)[1..]));
        page.Find(".delete-account").Submit();

        page.WaitForAssertion(() => Assert.Contains("The account of Sara Ahmad is permanently deleted.", page.Text("main > .notice")));
        Assert.Equal((1, HttpMethod.Delete), (rig.Calls(OfSara).Count, rig.Calls(OfSara)[0].Method));
        Assert.False(page.Has(".delete-account"));
        Assert.Equal(3, page.FindAll(".person").Count);
    }

    [Fact]
    public void The_box_for_deleting_closes_without_doing_anything()
    {
        using var rig = Rig();
        var page = Open(rig);

        First(page, "Delete permanently").Click();
        page.Button("Cancel").Click();

        Assert.False(page.Has(".delete-account"));
        Assert.Empty(rig.Calls(OfSara));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "This is the last Admin who can sign in. Add another Admin first.", "هذا آخر مسؤول يستطيع الدخول. أضف مسؤولاً آخر أولاً.")]
    [InlineData(HttpStatusCode.Conflict, "This is the only lead of a university. Appoint another lead first.", "هذا الممثل الرئيسي الوحيد لجامعة. عيّن غيره أولاً.")]
    [InlineData(HttpStatusCode.NotFound, "Account not found.", "لا يوجد حساب بهذا البريد.")]
    public void A_refusal_is_told_in_the_row_and_the_account_stays(HttpStatusCode status, string title, string shown)
    {
        using var rig = Rig(LanguageState.Arabic);
        rig.Refuse($"{OfSara}/archive", status, title).Refuse(OfSara, status, title);
        var page = Open(rig);

        First(page, "أرشفة").Click();
        page.Find(".person .confirm-yes").Click();
        page.WaitForAssertion(() => Assert.Contains(shown, page.Text(".person .api-problem")));

        First(page, "حذف نهائي").Click();
        page.Find(".delete-account input").Change(Sara);
        page.Find(".delete-account").Submit();
        page.WaitForAssertion(() => Assert.Contains(shown, page.Text(".delete-account .api-problem")));
        Assert.Single(rig.Calls(Accounts));
        Assert.Equal(Sara, page.Find(".delete-account input").GetAttribute("value"));
    }

    // ---------- the filters ----------

    [Theory]
    [InlineData("", "")]
    [InlineData("?search=%20sara%20ahmad%20", "search=sara ahmad")]
    [InlineData("?role=student&state=disabled", "role=Student&active=false")]
    [InlineData("?role=ADMIN&state=active", "role=Admin&active=true")]
    [InlineData("?state=archived", "archived=true")]
    [InlineData("?organization=9", "organizationId=9")]
    [InlineData("?role=boss&state=gone&organization=x&page=-2", "")] // typed by hand
    public void The_address_says_what_is_shown(string address, string asked)
    {
        using var rig = Rig();
        Open(rig, address);

        Assert.Equal(asked, Asked(rig));
        Assert.Single(rig.Calls(Accounts));
        Assert.EndsWith("page=1", rig.Calls(Accounts)[0].Query);
    }

    [Fact]
    public void Each_filter_goes_to_the_address_and_to_the_first_page()
    {
        using var rig = Rig();
        var page = Open(rig, "?page=3");

        page.Find("#u-search").Change("  Sara  ");
        page.Find("form.list-search").Submit(); // Enter does both: asked once
        page.WaitForAssertion(() => Assert.Equal("search=Sara", Asked(rig)));
        page.Find("#u-role").Change("Student");
        page.WaitForAssertion(() => Assert.Equal("search=Sara&role=Student", Asked(rig)));
        page.Find("#u-state").Change("disabled");
        page.WaitForAssertion(() => Assert.Equal("search=Sara&role=Student&active=false", Asked(rig)));
        Assert.Equal("admin/users?search=Sara&role=student&state=disabled", rig.Address);
        Assert.Equal(4, rig.Calls(Accounts).Count);

        page.Find("#u-role").Change("");
        page.Find("#u-state").Change("");
        page.Find("#u-search").Change("");
        page.WaitForAssertion(() => Assert.Equal("", Asked(rig)));
        Assert.Equal("admin/users", rig.Address);
    }

    [Fact]
    public void An_organization_is_found_by_its_name_and_taken_out_again()
    {
        using var rig = Rig();
        var page = Open(rig);

        page.Find("#u-organization").Input("exam");
        page.WaitForElement("[role=option]", TimeSpan.FromSeconds(5)).MouseDown();
        page.WaitForAssertion(() => Assert.Equal("organizationId=9", Asked(rig)));
        Assert.Equal("admin/users?organization=9", rig.Address);
        Assert.Equal("Example Company", page.Find("#u-organization").GetAttribute("value"));
        Assert.Empty(rig.Calls("api/organizations/9")); // its name is known

        page.Find("#u-organization").Input("");
        page.WaitForAssertion(() => Assert.Equal("", Asked(rig)));
        Assert.Equal("admin/users", rig.Address);
    }

    [Fact]
    public void An_organization_in_the_address_is_shown_by_its_name()
    {
        using var rig = Rig();
        var page = Open(rig, "?organization=9&role=evaluator");

        page.WaitForAssertion(() => Assert.Equal("Example Company", page.Find("#u-organization").GetAttribute("value")));
        Assert.Equal("Evaluator", page.Find("#u-role").GetAttribute("value"));
    }

    [Fact]
    public void An_empty_answer_offers_the_way_back_to_the_whole_list()
    {
        using var rig = Rig(LanguageState.Arabic);
        rig.Answer(Accounts, Page());
        var page = Open(rig, "?search=xyz");

        Assert.Contains("لا حسابات بهذه الشروط", page.Text(".empty-box"));
        Assert.Equal("admin/users", page.Find(".empty-box a").GetAttribute("href"));
    }

    [Fact]
    public void A_long_list_has_pages_that_keep_the_filters()
    {
        using var rig = Rig();
        rig.Answer(Accounts, new PagedResponse<AccountSummaryResponse>(Everybody(rig.Sample), 120, 2, 50));
        var page = Open(rig, "?role=student&page=2");

        Assert.Contains("page=2", rig.Calls(Accounts).Last().Query);
        Assert.Contains("Page 2 of 3", page.Text(".pager"));
        Assert.Equal(["admin/users?role=student", "admin/users?role=student&page=3"], page.FindAll(".pager a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public void A_list_that_does_not_load_can_be_asked_for_again()
    {
        using var rig = Rig();
        rig.Refuse(Accounts, HttpStatusCode.InternalServerError, "An unexpected error occurred.");
        var page = rig.OpenAt<AdminUsers>("admin/users");
        page.WaitForAssertion(() => Assert.True(page.HasButton("Try again")));

        rig.Answer(Accounts, Page(Everybody(rig.Sample)));
        page.Button("Try again").Click();
        page.WaitForAssertion(() => Assert.Equal(4, page.FindAll(".person").Count));
    }

    // ---------- the Admins' own tab ----------

    [Fact]
    public void The_Admins_are_in_their_own_tab_and_only_what_is_shown_is_loaded()
    {
        using var rig = Rig();
        rig.Answer("api/admin/staff", new[] { new StaffResponse(1, Samples.Admin, "Huda Salem", "Platform", true, Samples.Now) });
        var page = rig.OpenAt<AdminUsers>("admin/users?show=admins");
        page.WaitForAssertion(() => Assert.True(page.HasButton("Add a platform admin")));
        Assert.Empty(rig.Calls(Accounts));
        Assert.Equal("Admin team", page.Text(".pill-tabs [aria-current=page]"));

        rig.Nav.NavigateTo("admin/users");
        page.WaitForAssertion(() => Assert.Equal(4, page.FindAll(".person").Count));
        Assert.Equal("All accounts", page.Text(".pill-tabs [aria-current=page]"));
        Assert.Single(rig.Calls("api/admin/staff"));
    }

    // ---------- both languages ----------

    [Theory]
    [InlineData(LanguageState.Arabic)]
    [InlineData(LanguageState.English)]
    public void Nothing_on_the_page_is_in_the_other_language(string language)
    {
        using var rig = Rig(language);
        var page = Open(rig);
        page.Find(".person .mini-btn.danger").Click(); // the question too
        First(page, language == LanguageState.English ? "Archive" : "أرشفة").Click();
        First(page, language == LanguageState.English ? "Delete permanently" : "حذف نهائي").Click();

        var wrong = PageRig.Texts(page.Markup).Where(t => language == LanguageState.English ? RazorText.HasArabic(t) : t.Any(char.IsAsciiLetter) && !t.Contains('@') && t != "TalentBridge").Distinct().ToList();
        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }
}
