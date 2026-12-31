using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Services;

namespace frontend.Tests.Infrastructure;

/// <summary>A page of a signed-in account (bUnit), with the API's answers. A path without an answer gives a 404.</summary>
public abstract class SignedInRig<TRig> : IDisposable where TRig : SignedInRig<TRig>
{
    public FormRig Rig { get; }
    public Samples Sample { get; }
    public NavigationManager Nav => Rig.Nav;
    public string Address => Nav.ToBaseRelativePath(Nav.Uri);

    protected SignedInRig(string language, string email, string role, Func<Samples, string> name, int organizationId = 1)
    {
        Rig = new FormRig(language);
        Sample = new Samples(language);
        Rig.Client.SignInAsync(expiresIn: TimeSpan.FromHours(8), name: name(Sample), email: email, role: role, organizationId: organizationId).GetAwaiter().GetResult();
    }

    public TRig Answer(string path, object answer) => On(path, _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(answer)));
    public TRig Refuse(string path, HttpStatusCode status, string title) => On(path, _ => FakeApi.Problem(status, title));

    public TRig On(string path, Func<SeenRequest, HttpResponseMessage> answer)
    {
        Rig.Api.On(path, answer);
        return (TRig)this;
    }

    public List<SeenRequest> Calls(string path) => Rig.Api.Calls(path);

    /// <summary>A field of the last JSON that was sent to this path; null when it was not in it.</summary>
    public string? Sent(string path, string field)
    {
        using var body = JsonDocument.Parse(Calls(path).Last(c => c.Body.Length > 0).Body);
        return body.RootElement.TryGetProperty(field, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : null;
    }

    public IRenderedComponent<T> Open<T>(object? id = null) where T : IComponent =>
        Rig.Render<T>(p => { if (id is not null) Assert.True(p.TryAdd("Id", id)); });

    /// <summary>Opens the page at an address with a query.</summary>
    public IRenderedComponent<T> OpenAt<T>(string address) where T : IComponent
    {
        Nav.NavigateTo(address);
        return Rig.Render<T>();
    }

    public void Dispose() => Rig.Dispose();
}

public sealed class StudentRig : SignedInRig<StudentRig>
{
    public StudentRig(string language = LanguageState.English) : base(language, Samples.Me, "Student", s => s.Leader.FullName)
    {
        Answer("api/categories", new[] { new { id = 4, name = "Data Science and Artificial Intelligence" }, new { id = 15, name = "Marketing" } })
            .Answer("api/teams", Array.Empty<object>())
            .Answer("api/invitations", Array.Empty<object>())
            .Answer("api/submissions/mine", Array.Empty<object>())
            .Answer("api/job-offers/received", Array.Empty<object>())
            .Answer("api/statistics", Samples.OfStudent);
    }
}

public sealed class AdminRig : SignedInRig<AdminRig>
{
    public AdminRig(string language = LanguageState.English) : base(language, Samples.Admin, "Admin", s => s.T("هدى سالم", "Huda Salem")) =>
        Answer("api/statistics", Samples.OfAdmin).Answer(CollaborationResponse.List, Samples.Requests());
}

/// <summary>A representative, signed in as one of those in <see cref="Samples.CompanyDetails"/> or <see cref="Samples.UniversityDetails"/>.</summary>
public sealed class RepresentativeRig(string email, int organizationId, string language = LanguageState.English)
    : SignedInRig<RepresentativeRig>(language, email, "Representative", s => s.T("ممثل", "Representative"), organizationId);

/// <summary>A representative of <see cref="Samples.University"/>: its lead, or the representative of a college.</summary>
public sealed class UniversityRig : SignedInRig<UniversityRig>
{
    public const string Requests = "api/representation-requests", Transfers = "api/universities/1/major-transfers", Students = "api/universities/1/students",
        Colleges = "api/universities/1/colleges", Details = "api/organizations/1";

    /// <param name="college">Null for the lead.</param>
    public UniversityRig(int? college = null, string language = LanguageState.English)
        : base(language, college is null ? "lead@uni.example" : "eng@uni.example", "Representative", s => s.T("نور حسن", "Nour Hasan"))
    {
        var session = Rig.Client.Session;
        session.SetAccount(session.Account! with
        {
            OrganizationName = Sample.University.Name,
            OrganizationType = OrganizationTypes.University,
            IsLead = college is null,
            CollegeId = college,
            CollegeName = new[] { Sample.Engineering, Sample.Science }.FirstOrDefault(c => c.Id == college)?.Name,
        });
        Answer(Requests, new[] { Sample.Request }).Answer(Transfers, new[] { Sample.Transfer }).Answer(Students, new[] { Sample.Student, Sample.NewStudent })
            .Answer(Colleges, Sample.Colleges).Answer("api/categories", Samples.Categories).Answer(Details, Sample.UniversityDetails)
            .Answer("api/statistics", Samples.OfUniversity).Answer(CollaborationResponse.List, Samples.Requests(Sample.Asking(canAnswer: college is null)))
            .Answer("api/challenges", Samples.Page(Sample.Challenge with { PostedByOrganization = Sample.University, College = Sample.Engineering }));
    }
}

/// <summary>An evaluator of a company: the one in <see cref="Samples.CompanyDetails"/>.</summary>
public sealed class EvaluatorRig : SignedInRig<EvaluatorRig>
{
    public EvaluatorRig(string language = LanguageState.English) : base(language, "eva@company.example", "Evaluator", s => s.CompanyDetails.Evaluators[0].Name, 9) =>
        Answer("api/statistics", Samples.OfEvaluator);
}

/// <summary>A representative of <see cref="Samples.Company"/>.</summary>
public sealed class CompanyRig : SignedInRig<CompanyRig>
{
    public CompanyRig(string language = LanguageState.English)
        : base(language, "rep@company.example", "Representative", s => s.CompanyDetails.Representatives[0].Name, 9)
    {
        var session = Rig.Client.Session;
        session.SetAccount(session.Account! with { OrganizationName = Sample.Company.Name, OrganizationType = OrganizationTypes.Company });
        Answer("api/organizations/9", Sample.CompanyDetails).Answer("api/statistics", Samples.OfCompany).Answer("api/challenges", Samples.Page()).Answer("api/job-offers", Array.Empty<object>());
    }
}

internal static class Shown
{
    /// <summary>The text on the screen, with one space between words and without the marks around names.</summary>
    public static string Text<T>(this IRenderedComponent<T> page, string selector = "main") where T : IComponent =>
        Words(string.Join(' ', page.FindAll(selector).Select(e => e.TextContent)));

    public static string Words(string text) =>
        string.Join(' ', text.Replace("\u2068", "").Replace("\u2069", "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static bool Has<T>(this IRenderedComponent<T> page, string selector) where T : IComponent => page.FindAll(selector).Count > 0;

    /// <summary>The button with this text. A test fails when there is none, or more than one.</summary>
    public static AngleSharp.Dom.IElement Button<T>(this IRenderedComponent<T> page, string text) where T : IComponent =>
        Assert.Single(page.FindAll("button"), b => Words(b.TextContent) == text || b.GetAttribute("aria-label") == text);

    /// <summary>
    /// Presses a line of an open list as soon as it is there. It is found and pressed in one step on the page's own thread:
    /// an answer that comes in between draws the list again, and the line that was found before is gone.
    /// </summary>
    public static void PressLine<T>(this IRenderedComponent<T> page, Func<string, bool> isIt) where T : IComponent
    {
        AngleSharp.Dom.IElement Line() => page.FindAll(".search-list li").First(li => isIt(Words(li.TextContent)));
        page.WaitForAssertion(() => Line());
        page.InvokeAsync(() => Line().MouseDown()).GetAwaiter().GetResult();
        page.WaitForAssertion(() => Assert.False(page.Has(".search-list")));
    }

    public static bool HasButton<T>(this IRenderedComponent<T> page, string text) where T : IComponent =>
        page.FindAll("button").Any(b => Words(b.TextContent) == text || b.GetAttribute("aria-label") == text);
}
