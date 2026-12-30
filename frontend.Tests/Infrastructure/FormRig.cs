using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using TalentBridge.Auth;
using TalentBridge.Services;

namespace frontend.Tests.Infrastructure;

/// <summary>A page that a test fills in, clicks and sends (bUnit), without a browser and with the API faked.</summary>
public sealed class FormRig : BunitContext
{
    /// <summary>The session and the API client behind the page.</summary>
    public ClientRig Client { get; } = new();
    public FakeApi Api => Client.Api;
    public LanguageState Language { get; } = new();
    public MemoryTabStore<StartedRegistration> Kept { get; } = new();
    public MemoryTabStore<StartedPasswordReset> KeptReset { get; } = new();
    public MemoryTabStore<StartedTwoFactorReset> KeptLostPhone { get; } = new();
    public FakeSupportLive Live { get; } = new();
    public NavigationManager Nav => Services.GetRequiredService<NavigationManager>();

    // A test that passes never waits this long. The default of one second is too short for a busy machine.
    static FormRig() => DefaultWaitTimeout = TimeSpan.FromSeconds(10);

    public FormRig(string language = LanguageState.Arabic)
    {
        Language.SetLanguage(language);
        Language.OpenPage(translated: true);
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(Language)
            .AddSingleton<TimeProvider>(Client.Time)
            .AddSingleton(Client.Session)
            .AddSingleton(Client.Client)
            .AddSingleton<SignInService>()
            .AddSingleton<ITabStore<StartedRegistration>>(Kept)
            .AddSingleton<ITabStore<StartedPasswordReset>>(KeptReset)
            .AddSingleton<ITabStore<StartedTwoFactorReset>>(KeptLostPhone)
            .AddSingleton<VisitorClock>()
            .AddSingleton<ISupportLive>(Live)
            .AddSingleton<Photos>()
            .AddSingleton<OwnPictures>()
            .AddSingleton<UnreadNotifications>()
            .AddSingleton<UniversityCounts>()
            .AddSingleton<AdminCounts>();
    }

}
