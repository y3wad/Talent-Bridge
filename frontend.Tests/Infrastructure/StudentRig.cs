using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using TalentBridge.Services;

namespace frontend.Tests.Infrastructure;

/// <summary>A page of a signed-in student (bUnit), with the API's answers. A path without an answer gives a 404.</summary>
public sealed class StudentRig : IDisposable
{
    public FormRig Rig { get; }
    public Samples Sample { get; }
    public NavigationManager Nav => Rig.Nav;
    public string Address => Nav.ToBaseRelativePath(Nav.Uri);

    public StudentRig(string language = LanguageState.English)
    {
        Rig = new FormRig(language);
        Sample = new Samples(language);
        Rig.Client.SignInAsync(expiresIn: TimeSpan.FromHours(8), name: Sample.Leader.FullName).GetAwaiter().GetResult();
        Answer("api/categories", new[] { new { id = 4, name = "Data Science and Artificial Intelligence" }, new { id = 15, name = "Marketing" } })
            .Answer("api/teams", Array.Empty<object>())
            .Answer("api/invitations", Array.Empty<object>())
            .Answer("api/submissions/mine", Array.Empty<object>());
    }

    public StudentRig Answer(string path, object answer) => On(path, _ => FakeApi.Json(HttpStatusCode.OK, Samples.Json(answer)));
    public StudentRig Refuse(string path, HttpStatusCode status, string title) => On(path, _ => FakeApi.Problem(status, title));

    public StudentRig On(string path, Func<SeenRequest, HttpResponseMessage> answer)
    {
        Rig.Api.On(path, answer);
        return this;
    }

    public List<SeenRequest> Calls(string path) => Rig.Api.Calls(path);

    /// <summary>A field of the last JSON that was sent to this path.</summary>
    public string? Sent(string path, string field)
    {
        using var body = JsonDocument.Parse(Calls(path)[^1].Body);
        return body.RootElement.GetProperty(field).ToString();
    }

    public IRenderedComponent<T> Open<T>(Guid? id = null) where T : IComponent =>
        Rig.Render<T>(p => { if (id is { } value) Assert.True(p.TryAdd("Id", value)); });

    public void Dispose() => Rig.Dispose();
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

    public static bool HasButton<T>(this IRenderedComponent<T> page, string text) where T : IComponent =>
        page.FindAll("button").Any(b => Words(b.TextContent) == text || b.GetAttribute("aria-label") == text);
}
