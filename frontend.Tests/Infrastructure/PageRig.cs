using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using TalentBridge.Auth;
using TalentBridge.Components.Shared;
using TalentBridge.Services;

namespace frontend.Tests.Infrastructure;

/// <summary>Draws a page or a layout to HTML, without a browser and without the API.</summary>
public sealed partial class PageRig : IAsyncDisposable
{
    private readonly ServiceProvider services;
    private readonly HtmlRenderer renderer;

    /// <summary>The session and the API client behind the page.</summary>
    public ClientRig Client { get; } = new();
    public LanguageState Language { get; } = new();
    public RecordingJs Js { get; } = new();

    public PageRig(string language = LanguageState.Arabic)
    {
        Language.SetLanguage(language);
        services = new ServiceCollection()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddSingleton(Language)
            .AddSingleton<IJSRuntime>(Js)
            .AddSingleton<NavigationManager>(new StillNavigation())
            .AddSingleton<TimeProvider>(Client.Time)
            .AddSingleton(Client.Session)
            .AddSingleton(Client.Client)
            .AddSingleton<SignInService>()
            .AddSingleton<IRegistrationStore>(new MemoryRegistrationStore())
            .AddSingleton<VisitorClock>()
            .AddSingleton<ISupportLive>(new FakeSupportLive())
            .AddSingleton<NotificationState>().AddSingleton<CompanyNotificationState>().AddSingleton<UniversityNotificationState>()
            .AddSingleton<UniversityRequestsState>().AddSingleton<UniversityCounts>().AddSingleton<AdminCounts>()
            .BuildServiceProvider();
        renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
    }

    /// <summary>The pages marked [Translated].</summary>
    public static IEnumerable<Type> TranslatedPages =>
        typeof(LanguageState).Assembly.GetTypes().Where(TranslatedAttribute.IsOn).OrderBy(t => t.Name);

    /// <summary>The whole page with its layout and title, as Routes.razor draws it.</summary>
    public Task<string> DrawPageAsync(Type page) => DrawAsync(builder =>
    {
        builder.OpenComponent<HeadOutlet>(0);
        builder.CloseComponent();
        builder.OpenComponent<PageLanguage>(1);
        builder.AddComponentParameter(2, nameof(PageLanguage.Translated), TranslatedAttribute.IsOn(page));
        builder.AddComponentParameter(3, nameof(PageLanguage.ChildContent), (RenderFragment)(inner =>
        {
            inner.OpenComponent<RouteView>(0);
            inner.AddComponentParameter(1, nameof(RouteView.RouteData), new RouteData(page, new Dictionary<string, object?>()));
            inner.AddComponentParameter(2, nameof(RouteView.DefaultLayout), typeof(TalentBridge.Components.Layout.AppLayout));
            inner.CloseComponent();
        }));
        builder.CloseComponent();
    });

    /// <summary>A layout around an empty translated page.</summary>
    public Task<string> DrawLayoutAsync(Type layout)
    {
        Language.OpenPage(translated: true);
        return DrawAsync(builder =>
        {
            builder.OpenComponent<LayoutView>(0);
            builder.AddComponentParameter(1, nameof(LayoutView.Layout), layout);
            builder.CloseComponent();
        });
    }

    public Task<string> DrawAsync(RenderFragment content) => renderer.Dispatcher.InvokeAsync(async () =>
    {
        HtmlRootComponent root = await renderer.RenderComponentAsync<Holder>(
            ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(Holder.ChildContent)] = content }));
        return root.ToHtmlString();
    });

    /// <summary>What a visitor reads or hears: the texts between the tags, and the texts in attributes.</summary>
    public static List<string> Texts(string html)
    {
        html = Choice().Replace(html, string.Empty); // the value of a radio button, a checkbox or a line of a list is never shown
        var attributes = TextAttribute().Matches(html).Select(m => m.Groups[1].Value);
        var between = Tag().Split(html);
        return attributes.Concat(between).Select(t => WebUtility.HtmlDecode(t).Trim()).Where(t => t.Length > 0).ToList();
    }

    public async ValueTask DisposeAsync()
    {
        await renderer.DisposeAsync();
        await services.DisposeAsync();
    }

    [GeneratedRegex("""\s(?:placeholder|alt|title|aria-label|value)="([^"]*)"(?=[^<]*>)""")]
    private static partial Regex TextAttribute();

    [GeneratedRegex("""<input[^>]*type="(?:radio|checkbox)"[^>]*>|(?<=<(?:option|select)\b[^>]*)\svalue="[^"]*"(?=[^>]*>)""")]
    private static partial Regex Choice();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    public sealed class Holder : ComponentBase
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }
        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
    }

    private sealed class StillNavigation : NavigationManager
    {
        public StillNavigation() => Initialize("http://localhost/", "http://localhost/");
        protected override void NavigateToCore(string uri, NavigationOptions options) { }
    }
}

/// <summary>Records the calls to js/app.js.</summary>
public sealed class RecordingJs : IJSRuntime
{
    public List<string> Calls { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Calls.Add($"{identifier}({string.Join(", ", args ?? [])})");
        return ValueTask.FromResult(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken ct, object?[]? args) => InvokeAsync<TValue>(identifier, args);
}
