using Bunit;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Components.Pages.Company;
using TalentBridge.Components.Pages.University;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>What a representative sees and may do with the people of their own organization (D55, D63, D64, D113).</summary>
public class OrganizationPeopleTests
{
    private static IRenderedComponent<T> Open<T>(RepresentativeRig rig, OrganizationDetailResponse details) where T : IComponent
    {
        var page = rig.Answer($"api/organizations/{details.Organization.Id}", details).Open<T>();
        page.WaitForAssertion(() => Assert.True(page.Has(".people")));
        return page;
    }

    private static AngleSharp.Dom.IElement Row<T>(IRenderedComponent<T> page, string name) where T : IComponent =>
        Assert.Single(page.FindAll(".person"), p => p.TextContent.Contains(name));

    private static string[] Buttons(AngleSharp.Dom.IElement row) => [.. row.QuerySelectorAll("button").Select(b => Shown.Words(b.TextContent))];

    [Fact]
    public void A_company_representative_manages_the_evaluators_and_only_sees_the_representatives()
    {
        using var rig = new RepresentativeRig("rep@company.example", 9);
        var page = Open<CompanyPeople>(rig, rig.Sample.CompanyDetails);

        Assert.Equal(["Rename", "Disable"], Buttons(Row(page, "Dana Faris"))); // the two-factor reset is for Admins
        Assert.Empty(Buttons(Row(page, "Samer Ali")));
        Assert.False(page.HasButton("Add a representative"));

        const string path = "api/organizations/9/evaluators";
        rig.Answer(path, new EvaluatorResponse(33, "new@company.example", "Omar Zaid", null, true));
        page.Button("Add an evaluator").Click();
        page.Find("#new-evaluator-name").Change("Omar Zaid");
        page.Find("#new-evaluator-email").Change("new@company.example");
        page.Find(".account-form").Submit();
        page.WaitForAssertion(() => Assert.Contains("new@company.example", page.Text(".added-account")));
        Assert.Equal(2, rig.Calls("api/organizations/9").Count); // the list was read again
    }

    [Fact]
    public void A_college_representative_manages_the_evaluators_of_that_college()
    {
        using var rig = new RepresentativeRig("ENG@uni.example", 1);
        var details = rig.Sample.UniversityDetails;
        details = details with { Evaluators = [.. details.Evaluators, new EvaluatorResponse(34, "sci@uni.example", "Huda Omar", rig.Sample.Science, true)] };
        var page = Open<UniversityPeople>(rig, details);

        Assert.Contains("You manage the evaluators of your college.", page.Text());
        Assert.Equal(["Rename", "Disable"], Buttons(Row(page, "Lina Saad")));
        Assert.Empty(Buttons(Row(page, "Huda Omar")));
        page.Button("Add an evaluator").Click();
        Assert.Equal(["Choose...", "Engineering"], page.FindAll("#new-evaluator-place option").Select(o => o.TextContent));
        Assert.Empty(Buttons(Row(page, "Nour Hasan")));
    }

    [Theory]
    [InlineData(true, "Science")]                 // Engineering has a representative, who manages its evaluators
    [InlineData(false, "Engineering", "Science")] // its representative is disabled
    public void The_lead_manages_the_evaluators_of_colleges_without_an_active_representative(bool active, params string[] managed)
    {
        using var rig = new RepresentativeRig("lead@uni.example", 1);
        var details = rig.Sample.UniversityDetails;
        details = details with { Representatives = [details.Representatives[0], details.Representatives[1] with { IsActive = active }] };
        var page = Open<UniversityPeople>(rig, details);

        Assert.Equal(!active, Buttons(Row(page, "Lina Saad")).Length > 0);
        page.Button("Add an evaluator").Click();
        Assert.Equal(["Choose...", .. managed], page.FindAll("#new-evaluator-place option").Select(o => o.TextContent));

        // The colleges' representatives, but not the lead.
        Assert.Equal(["Rename", "Move"], Buttons(Row(page, "Rami Zaid")).Take(2));
        Assert.Empty(Buttons(Row(page, "Nour Hasan")));
        Assert.True(page.HasButton("Add a representative"));
    }

    [Fact]
    public void When_every_college_has_a_representative_the_lead_only_sees_the_evaluators()
    {
        using var rig = new RepresentativeRig("lead@uni.example", 1, LanguageState.Arabic);
        var details = rig.Sample.UniversityDetails;
        var page = Open<UniversityPeople>(rig, details with { Representatives = [details.Representatives[0], details.Representatives[1] with { IsActive = true }], Colleges = [details.Colleges[0]] });

        Assert.False(page.HasButton("إضافة مقيّم"));
        Assert.Empty(Buttons(Row(page, "لينا سعد")));
        Assert.Contains("يدير ممثلو كل كلية مقيّميها", page.Text());
        Assert.DoesNotContain("لم تُضف كلية بعد", page.Text());
    }
}
