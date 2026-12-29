using System.Net;
using Bunit;
using frontend.Tests.Infrastructure;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Admin;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>Companies and universities, their representatives and evaluators, and any account by its email (D113).</summary>
public class AdminOrganizationsTests
{
    private const string All = "api/organizations";

    private static IRenderedComponent<AdminOrganization> Open(AdminRig rig, OrganizationDetailResponse details)
    {
        var id = details.Organization.Id;
        var page = rig.Answer($"{All}/{id}", details).Open<AdminOrganization>(id);
        page.WaitForAssertion(() => Assert.True(page.Has(".review-head")));
        return page;
    }

    // ---------- the list and a new organization ----------

    [Fact]
    public void The_list_is_filtered_by_the_address()
    {
        using var rig = new AdminRig();
        rig.Answer(All, new[] { rig.Sample.UniversityDetails.Organization, rig.Sample.UniversityDetails.Organization with { Id = 2, Name = "New University", RepresentativeCount = 0, IsPartner = false } });

        var page = rig.OpenAt<AdminOrganizations>("admin/organizations?show=universities&search=uni");

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".row-card").Count));
        Assert.Equal("?type=University&search=uni", Assert.Single(rig.Calls(All)).Query);
        Assert.All(["Example University", "Irbid", "2 representatives", "Partner"], text => Assert.Contains(text, Shown.Words(page.FindAll(".row-card")[0].TextContent)));
        Assert.Contains("No representative", Shown.Words(page.FindAll(".row-card")[1].TextContent));
    }

    [Fact]
    public void A_company_is_added_without_what_was_typed_for_a_university()
    {
        using var rig = new AdminRig();
        rig.Answer(All, Array.Empty<object>());
        var page = rig.OpenAt<AdminOrganizations>("admin/organizations");
        page.Button("Add an organization").Click();

        page.Find("input[value=university]").Change("university");
        page.Find("#o-domain").Change("uni.example");
        page.Find("input[type=checkbox]").Change(true);
        page.Find("input[value=company]").Change("company");
        Assert.False(page.Has("#o-domain"));
        page.Find("#o-name").Change("Example Company");
        rig.Answer(All, rig.Sample.CompanyDetails.Organization);
        page.Find(".account-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("admin/organizations/9", rig.Address));
        Assert.Equal(("Company", "False", null), (rig.Sent(All, "type"), rig.Sent(All, "isPartner"), rig.Sent(All, "emailDomain")));
    }

    [Fact]
    public void A_partner_university_needs_its_domain_and_a_refusal_keeps_the_form()
    {
        using var rig = new AdminRig(LanguageState.Arabic);
        rig.Answer(All, Array.Empty<object>());
        var page = rig.OpenAt<AdminOrganizations>("admin/organizations");
        page.Button("إضافة جهة").Click();
        page.Find("input[value=university]").Change("university");
        Assert.False(page.Find("#o-domain").HasAttribute("required"));
        page.Find("input[type=checkbox]").Change(true);
        Assert.True(page.Find("#o-domain").HasAttribute("required"));

        page.Find("#o-name").Change("جامعة المثال");
        page.Find("#o-domain").Change("uni.example");
        rig.Refuse(All, HttpStatusCode.Conflict, "A university with this name already exists.");
        page.Find(".account-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("توجد جهة من النوع نفسه بهذا الاسم.", page.Text(".api-problem")));
        Assert.Equal(("University", "True", "uni.example"), (rig.Sent(All, "type"), rig.Sent(All, "isPartner"), rig.Sent(All, "emailDomain")));
        Assert.Equal("جامعة المثال", page.Find("#o-name").GetAttribute("value"));
    }

    // ---------- the people of an organization ----------

    [Fact]
    public void The_page_shows_the_people_and_the_colleges()
    {
        using var rig = new AdminRig();
        rig.Answer("api/universities/1/colleges", rig.Sample.Colleges).Answer("api/categories", Samples.Categories);
        var page = Open(rig, rig.Sample.UniversityDetails);

        Assert.All(["Example University", "@uni.example", "Partner"], text => Assert.Contains(text, page.Text(".review-head")));
        Assert.All(["Nour Hasan", "Lead", "Rami Zaid", "Disabled", "Lina Saad"], text => Assert.Contains(text, page.Text()));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".college").Count));
        Assert.All(["Engineering", "2 majors", "25 students", "1 representative", "Water Engineering"], text => Assert.Contains(text, Shown.Words(page.FindAll(".college")[0].TextContent)));
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == "admin/organizations/1/students");

        // A university that is not a partner has nobody else for this (D117).
        rig.Answer("api/colleges/12/majors", new MajorOption(121, "Physics"));
        page.FindAll(".college")[1].QuerySelectorAll("button").First(b => Shown.Words(b.TextContent) == "Add a major").Click();
        page.Find("#new-major-12-name").Change("Physics");
        page.Find(".major-form").Submit();
        page.WaitForAssertion(() => Assert.False(page.Has(".major-form")));
        Assert.Equal(("Physics", null), (rig.Sent("api/colleges/12/majors", "name"), rig.Sent("api/colleges/12/majors", "categoryId")));
    }

    [Fact]
    public void A_new_representative_of_a_college_gets_a_password_that_is_shown_once()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.UniversityDetails);
        var path = $"{All}/1/representatives";
        rig.Answer(path, new RepresentativeResponse(40, "new@uni.example", "Maha Issa", false, rig.Sample.Science, true));

        page.Button("Add a representative").Click();
        Assert.Equal(["Choose...", "Engineering", "Science"], page.FindAll("#new-representative-place option").Select(o => o.TextContent)); // it has a lead already
        var password = page.Find("#new-representative-password").GetAttribute("value")!;
        page.Find("#new-representative-name").Change("Maha Issa");
        page.Find("#new-representative-email").Change("New@uni.example");
        page.Find("#new-representative-place").Change("12");
        page.Find(".account-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("new@uni.example", page.Text(".added-account")));
        Assert.Contains(password, page.Text(".added-account"));
        Assert.Equal((password, "12", null), (rig.Sent(path, "password"), rig.Sent(path, "collegeId"), rig.Sent(path, "isLead")));
        Assert.Equal(2, rig.Calls($"{All}/1").Count); // the list was read again
        page.Button("Done, hide it").Click();
        Assert.DoesNotContain(password, page.Markup);
    }

    [Fact]
    public void The_first_representative_of_a_new_university_is_its_lead()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.UniversityDetails with { Representatives = [], Colleges = [], Evaluators = [] });
        var path = $"{All}/1/representatives";
        rig.Answer(path, new RepresentativeResponse(41, "lead2@uni.example", "Nour Hasan", true, null, true));

        Assert.False(page.HasButton("Add an evaluator")); // an evaluator belongs to a college
        page.Button("Add a representative").Click();
        page.Find("#new-representative-name").Change("Nour Hasan");
        page.Find("#new-representative-email").Change("lead2@uni.example");
        page.Find(".account-form").Submit();

        page.WaitForAssertion(() => Assert.True(page.Has(".added-account")));
        Assert.Equal(("True", null), (rig.Sent(path, "isLead"), rig.Sent(path, "collegeId")));
    }

    [Fact]
    public void A_companys_evaluator_has_no_college()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.CompanyDetails);
        rig.Refuse($"{All}/9/evaluators", HttpStatusCode.Conflict, "This email is already registered.");

        page.Button("Add an evaluator").Click();
        Assert.False(page.Has("#new-evaluator-place"));
        page.Find("#new-evaluator-name").Change("Dana Faris");
        page.Find("#new-evaluator-email").Change("eva@company.example");
        page.Find(".account-form").Submit();

        page.WaitForAssertion(() => Assert.Contains("This email is already registered.", page.Text(".api-problem")));
        Assert.Equal("Dana Faris", page.Find("#new-evaluator-name").GetAttribute("value"));
    }

    [Fact]
    public void A_representative_moves_to_another_college()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.UniversityDetails);
        var path = $"{All}/1/representatives/23/college";
        rig.Answer(path, rig.Sample.UniversityDetails.Representatives[1] with { College = rig.Sample.Science });

        page.Button("Move").Click(); // the lead has no such button
        Assert.Equal(["Choose...", "Science"], page.FindAll("#move-23 option").Select(o => o.TextContent));
        page.Find("#move-23").Change("12");
        page.Find(".inline-form").Submit();

        page.WaitForAssertion(() => Assert.False(page.Has(".inline-form")));
        Assert.Equal("12", rig.Sent(path, "collegeId"));
    }

    [Fact]
    public void Disabling_asks_first_and_enabling_does_not()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.UniversityDetails);
        var (lead, other) = ($"{All}/1/representatives/22/active", $"{All}/1/representatives/23/active");
        rig.Answer(lead, rig.Sample.UniversityDetails.Representatives[0]).Answer(other, rig.Sample.UniversityDetails.Representatives[1]);

        page.FindAll(".person")[0].QuerySelector(".mini-btn.danger")!.Click();
        Assert.Empty(rig.Calls(lead));
        page.Find(".confirm-yes").Click();
        page.WaitForAssertion(() => Assert.Equal("False", rig.Sent(lead, "isActive")));

        page.Button("Enable").Click();
        page.WaitForAssertion(() => Assert.Equal("True", rig.Sent(other, "isActive")));
    }

    [Fact]
    public void Two_factor_is_reset_for_the_person_of_the_row()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.CompanyDetails);
        const string path = "api/admin/accounts/eva%40company.example/2fa/reset";
        rig.On(path, _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        page.FindAll(".person")[1].QuerySelectorAll("button").Last().Click();
        page.Find(".confirm-yes").Click();

        page.WaitForAssertion(() => Assert.Contains("sets it up again", Shown.Words(page.FindAll(".person")[1].TextContent)));
        Assert.Single(rig.Calls(path));
    }

    [Fact]
    public void An_evaluator_is_renamed()
    {
        using var rig = new AdminRig();
        var page = Open(rig, rig.Sample.CompanyDetails);
        var path = $"{All}/9/evaluators/31";
        rig.Answer(path, rig.Sample.CompanyDetails.Evaluators[0] with { Name = "Dana F. Haddad" });

        page.Button("Rename").Click();
        Assert.Equal("Dana Faris", page.Find("#rename-31").GetAttribute("value"));
        page.Find("#rename-31").Change(" Dana F. Haddad ");
        page.Find(".inline-form").Submit();

        page.WaitForAssertion(() => Assert.Equal("Dana F. Haddad", rig.Sent(path, "name")));
    }

    // ---------- any account ----------

    [Fact]
    public void An_account_is_disabled_enabled_and_reset_by_its_email()
    {
        using var rig = new AdminRig();
        const string account = "api/admin/accounts/sara%2Bx%40uni.example";
        rig.Answer($"{account}/disable", new AccountStatusResponse("sara+x@uni.example", "Student", false))
            .Answer($"{account}/enable", new AccountStatusResponse("sara+x@uni.example", "Student", true))
            .On($"{account}/2fa/reset", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var page = rig.Open<AdminUsers>();
        Assert.All(page.FindAll(".account-actions button"), b => Assert.True(b.HasAttribute("disabled"))); // no email yet

        page.Find("#u-email").Change(" sara+x@uni.example ");
        page.Button("Disable").Click();
        Assert.Empty(rig.Calls($"{account}/disable"));
        page.Find(".confirm-yes").Click();
        page.WaitForAssertion(() => Assert.Contains("sara+x@uni.example: the account is disabled.", page.Text(".notice")));

        page.Button("Enable").Click();
        page.WaitForAssertion(() => Assert.Contains("the account is enabled.", page.Text(".notice")));

        page.Button("Reset").Click();
        page.Find(".confirm-yes").Click();
        page.WaitForAssertion(() => Assert.Contains("two-factor is reset", page.Text(".notice")));
    }

    [Fact]
    public void The_own_account_is_left_alone_and_an_unknown_one_is_said_so()
    {
        using var rig = new AdminRig(LanguageState.Arabic);
        var page = rig.Refuse("api/admin/accounts/nobody%40uni.example/enable", HttpStatusCode.NotFound, "Account not found.").Open<AdminUsers>();

        page.Find("#u-email").Change(Samples.Admin.ToUpperInvariant());
        Assert.Contains("هذا حسابك أنت", page.Text());
        Assert.All(page.FindAll(".account-actions button"), b => Assert.True(b.HasAttribute("disabled")));

        page.Find("#u-email").Change("nobody@uni.example");
        page.Button("تفعيل").Click();
        page.WaitForAssertion(() => Assert.Contains("لا يوجد حساب بهذا البريد.", page.Text(".api-problem")));
    }
}
