using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Serialization;
using frontend.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Services;

namespace frontend.Tests;

/// <summary>The live connection to the support hub (D120), against a real hub with the names and events of the backend's.</summary>
public sealed class SupportLiveTests : IAsyncLifetime
{
    private const string Token = "access-1", Rep = "rep@company.example";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly ClientRig rig = new();
    private readonly HubState state = new();
    private readonly Samples sample = new(LanguageState.English);
    private readonly ConcurrentQueue<string> news = new();
    private WebApplication hub = default!;
    private SupportLive live = default!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(state);
        builder.Services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        hub = builder.Build();
        hub.Use(async (context, next) =>
        {
            var token = context.Request.Headers.Authorization.ToString().Replace("Bearer ", "");
            state.Requests.Enqueue(new(context.Request.Host.Value!, context.Request.Headers["X-Forwarded-For"].ToString(), token, context.Request.QueryString.Value ?? ""));
            if (state.Down)
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            else if (!state.Accepted.Contains(token))
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            else
                await next();
        });
        hub.MapHub<Support>("/hubs/support");
        await hub.StartAsync();

        rig.Settings.BaseUrl = hub.Urls.Single();
        live = new SupportLive(rig.Client, rig.Session, new SignInService(rig.Client, rig.Session), rig.Address, Options.Create(rig.Settings), rig.Time, NullLogger<SupportLive>.Instance)
        {
            Pauses = [TimeSpan.FromMilliseconds(20)],
        };
        live.MessageAdded += m => news.Enqueue($"message {m.Id} {m.SenderRole}");
        live.ThreadChanged += t => news.Enqueue($"thread {t.Id} {t.Status}");
        live.Missed += () => news.Enqueue("missed");
        live.StateChanged += () => news.Enqueue(live.IsLost ? "lost" : "found");
        await rig.SignInAsync(email: Rep, role: "Representative");
    }

    public async Task DisposeAsync()
    {
        await live.DisposeAsync();
        await hub.DisposeAsync();
    }

    private static async Task Until(Func<bool> happened, string what)
    {
        for (var end = DateTime.UtcNow + Patience; !happened(); await Task.Delay(10))
            Assert.True(DateTime.UtcNow < end, $"It did not happen: {what}");
    }

    private Task Heard(string what, int times = 1) => Until(() => news.Count(n => n == what) >= times, $"{what}, {times}; heard: {string.Join(", ", news)}");

    private IHubContext<Support> Hub => hub.Services.GetRequiredService<IHubContext<Support>>();
    private Task Tell(string what, object? about = null, string to = "thread-61") =>
        about is null ? Hub.Clients.All.SendAsync(what) : Hub.Clients.Group(to).SendAsync(what, about);

    private async Task ConnectAsync()
    {
        await live.JoinAsync(61); // before there is a connection: it is joined with it
        live.Open();
        await Heard("missed");
    }

    [Fact]
    public async Task It_connects_as_the_user_like_every_other_call_and_hears_about_the_conversation()
    {
        await ConnectAsync();

        Assert.All(state.Requests, request => Assert.Equal((rig.Settings.Host, "203.0.113.7", Token), (request.Host, request.User, request.Token)));
        Assert.DoesNotContain(state.Requests, request => request.Query.Contains(Token)); // addresses end up in logs
        Assert.Equal(["join 61"], state.Calls);

        await Tell("MessageAdded", new { id = 5, threadId = 61, senderEmail = "a@site.example", senderName = "Huda", senderRole = "Admin", body = "Hello", sentAt = Samples.Now });
        await Tell("ThreadUpdated", sample.Talk);
        await Tell("ThreadListChanged", sample.OldTalk, to: "inbox");
        await Tell("ThreadOpened", sample.Report, to: "inbox");

        await Heard("thread 62 Open");
        Assert.Equal(["missed", "message 5 Admin", "thread 61 Open", "thread 60 Closed", "thread 62 Open"], news);
        Assert.False(live.IsLost);
    }

    [Fact]
    public async Task A_conversation_is_joined_and_left_on_the_open_connection()
    {
        await ConnectAsync();

        await live.JoinAsync(62);
        Assert.Contains("join 62", state.Calls); // done when the call returns
        live.Leave(61);
        await Until(() => state.Calls.Contains("leave 61"), "leaving");
        await live.JoinAsync(404); // the hub refuses it: the page learns that from the API

        Assert.False(live.IsLost);
        await Tell("ThreadUpdated", sample.Report, to: "thread-62");
        await Heard("thread 62 Open");
    }

    [Fact]
    public async Task A_lost_connection_comes_back_joins_again_and_says_that_something_may_be_missing()
    {
        await ConnectAsync();
        state.Down = true;

        state.AbortAll();
        await Heard("lost");
        Assert.True(live.IsLost);
        await Task.Delay(100); // it goes on trying
        state.Down = false;

        await Heard("missed", 2);
        Assert.Equal(["missed", "lost", "found", "missed"], news);
        Assert.Equal(["join 61", "join 61"], state.Calls);
        await Tell("ThreadUpdated", sample.Talk);
        await Heard("thread 61 Open");
    }

    [Fact]
    public async Task An_api_that_is_not_there_yet_is_tried_until_it_is()
    {
        state.Down = true;
        live.Open();
        await Heard("lost");

        state.Down = false;

        await Heard("missed");
        Assert.False(live.IsLost);
    }

    [Fact]
    public async Task A_token_that_is_refused_is_renewed()
    {
        rig.Api.On("api/auth/refresh", _ => FakeApi.Json(HttpStatusCode.OK, FakeApi.Tokens("access-2", "refresh-2", rig.Time.Now.AddMinutes(15), Rep)));
        state.Accepted = ["access-2"]; // the signing key was changed

        live.Open();

        await Heard("missed");
        Assert.Single(rig.Api.Calls("api/auth/refresh"));
        Assert.Equal("access-2", state.Requests.Last().Token);
    }

    [Fact]
    public async Task Without_a_session_there_is_no_connection_and_signing_out_ends_it()
    {
        await ConnectAsync();
        rig.Api.On("api/auth/logout", _ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await rig.Client.SignOutAsync();
        await Until(() => state.Open.IsEmpty, "the end of the connection");
        live.Open();
        await Task.Delay(100);

        Assert.Empty(state.Open);
        Assert.False(live.IsLost); // nothing is missing, there is nobody to tell
        Assert.Equal(["missed"], news);
    }

    [Fact]
    public async Task The_next_account_gets_a_connection_of_its_own_with_nothing_of_the_old_one()
    {
        await ConnectAsync();
        state.Accepted = ["access-9"];
        await rig.SignInAsync(access: "access-9", email: "other@company.example", role: "Representative");
        await Until(() => state.Open.IsEmpty, "the end of the old connection");

        live.Open();

        await Heard("missed", 2);
        Assert.Equal("access-9", state.Requests.Last().Token);
        Assert.Equal(["join 61"], state.Calls); // the old account's conversation is not joined again
    }

    [Fact]
    public async Task When_the_account_moves_to_another_college_the_site_learns_it_first()
    {
        rig.Api.On("api/auth/me", _ => FakeApi.Json(HttpStatusCode.OK, $$"""{"email":"{{Rep}}","role":"Representative","name":"Rami Zaid","organizationId":1}"""))
            .On("api/organizations/1", _ => FakeApi.Json(HttpStatusCode.OK, """
                {"organization":{"id":1,"name":"Example University","type":"University","isPartner":true},
                 "representatives":[{"id":23,"email":"rep@company.example","name":"Rami Zaid","isLead":false,"college":{"id":12,"name":"Science"},"isActive":true}]}
                """));
        await ConnectAsync();
        int? collegeWhenTold = null;
        live.Missed += () => collegeWhenTold = rig.Session.Account!.CollegeId;

        await Tell("AccessChanged");

        await Heard("missed", 2);
        Assert.Equal(12, collegeWhenTold);
        Assert.Equal(["join 61", "join 61"], state.Calls);
    }

    [Fact]
    public async Task Closing_the_tab_closes_the_connection()
    {
        await ConnectAsync();

        await live.DisposeAsync();
        await Until(() => state.Open.IsEmpty, "the end of the connection");
        live.Open();
        await Task.Delay(50);

        Assert.Empty(state.Open);
        Assert.Equal(["missed"], news);
    }

    public sealed record SeenConnection(string Host, string User, string Token, string Query);

    public sealed class HubState
    {
        public ConcurrentQueue<SeenConnection> Requests { get; } = new();
        public ConcurrentQueue<string> Calls { get; } = new();
        public ConcurrentDictionary<string, HubCallerContext> Open { get; } = new();
        public string[] Accepted { get; set; } = [Token];
        public bool Down { get; set; }
        public void AbortAll() { foreach (var connection in Open.Values) connection.Abort(); }
    }

    public sealed class Support(HubState state) : Hub
    {
        public override async Task OnConnectedAsync()
        {
            state.Open[Context.ConnectionId] = Context;
            await Groups.AddToGroupAsync(Context.ConnectionId, "inbox");
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            state.Open.TryRemove(Context.ConnectionId, out _);
            return Task.CompletedTask;
        }

        public async Task JoinThread(int threadId)
        {
            if (threadId == 404)
                throw new HubException("Thread not found.");
            await Groups.AddToGroupAsync(Context.ConnectionId, $"thread-{threadId}");
            state.Calls.Enqueue($"join {threadId}");
        }

        public async Task LeaveThread(int threadId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"thread-{threadId}");
            state.Calls.Enqueue($"leave {threadId}");
        }
    }
}
