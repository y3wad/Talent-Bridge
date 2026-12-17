using System.Text.Json;
using backend.Tests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace backend.Tests;

/// <summary>
/// Support threads (UC40–UC44, D23, D54, D55): opening, replying, assigning, closing and reopening over REST, the
/// college scope of a university's threads, reporting a student, moving threads, and the live hub at /hubs/support.
/// </summary>
public class SupportTests(ApiFactory api) : ApiTest(api)
{
    private const string Threads = "/api/support/threads";

    private record University(int Id, string Domain, int C1, int C2, Session Lead, Session Rep1, Session Rep2);

    private async Task<University> SetUpUniversity()
    {
        var (uni, domain) = await CreatePartnerUniversity();
        var c1 = await CreateCollege(uni, "Engineering");
        var c2 = await CreateCollege(uni, "Business");
        return new University(uni, domain, c1, c2,
            await AddRepresentative(uni, isLead: true),
            await AddRepresentative(uni, collegeId: c1),
            await AddRepresentative(uni, collegeId: c2));
    }

    private async Task<int> RepresentativeId(int organizationId, Session rep)
    {
        var detail = await Get($"/api/organizations/{organizationId}", await Admin());
        Expect(detail, 200);
        return detail["representatives"].EnumerateArray()
            .Single(r => r.GetProperty("email").GetString() == rep.Email).GetProperty("id").GetInt32();
    }

    private async Task<int> AddMajor(int collegeId, string name)
    {
        var answer = await Post($"/api/colleges/{collegeId}/majors", new { name }, await Admin());
        Expect(answer, 201);
        return answer["id"].GetInt32();
    }

    private async Task<int> Open(Session who, object body)
    {
        var answer = await Post(Threads, body, who);
        Expect(answer, 201);
        return answer["thread"].GetProperty("id").GetInt32();
    }

    private async Task<int[]> Listed(Session who, string query = "")
    {
        var answer = await Get(Threads + query, who);
        Expect(answer, 200);
        return answer.Json.EnumerateArray().Select(t => t.GetProperty("id").GetInt32()).Order().ToArray();
    }

    private static int? CollegeOf(Answer thread) =>
        thread["college"].ValueKind == JsonValueKind.Null ? null : thread["college"].GetProperty("id").GetInt32();

    // ---------- REST: companies, Admins, status ----------

    [Fact]
    public async Task A_company_representative_talks_with_Admins()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var colleague = await AddRepresentative(company);
        var other = await AddRepresentative(await CreateCompany());
        var admin = await Admin();

        var opened = await Post(Threads, new { subject = "  Posting problem ", body = " The form fails. " }, rep);
        Expect(opened, 201);
        var thread = opened["thread"];
        var id = thread.GetProperty("id").GetInt32();
        Assert.Equal("Posting problem", thread.GetProperty("subject").GetString());
        Assert.Equal("Open", thread.GetProperty("status").GetString());
        Assert.Equal("Company", thread.GetProperty("organization").GetProperty("type").GetString());
        Assert.Equal(rep.Email, thread.GetProperty("representative").GetProperty("email").GetString());
        Assert.Equal(JsonValueKind.Null, thread.GetProperty("assignedAdmin").ValueKind);
        Assert.False(thread.GetProperty("universityWide").GetBoolean());
        var first = Assert.Single(opened["messages"].EnumerateArray());
        Assert.Equal("The form fails.", first.GetProperty("body").GetString());
        Assert.Equal("Representative", first.GetProperty("senderRole").GetString());

        Expect(await Post(Threads, new { subject = " ", body = "x" }, rep), 400);
        Expect(await Post(Threads, new { subject = "S", body = "B", collegeId = 1 }, rep), 400, "no college");
        Expect(await Post(Threads, new { subject = "S", body = "B", reportedStudentEmail = "a@b.test" }, rep), 400, "report a student");
        Expect(await Post(Threads, new { subject = "S", body = "B", representativeId = await RepresentativeId(company, colleague) }, rep), 403, "for themselves");

        // Every representative of the company and every Admin sees it; other companies do not.
        Assert.Equal([id], await Listed(colleague));
        Assert.Equal([id], await Listed(admin));
        Assert.Empty(await Listed(other));
        Expect(await Get($"{Threads}/{id}", other), 404);
        Expect(await Post($"{Threads}/{id}/messages", new { body = "hi" }, other), 404);

        var reply = await Post($"{Threads}/{id}/messages", new { body = "  We are on it. " }, admin);
        Expect(reply, 201);
        Assert.Equal("We are on it.", reply["body"].GetString());
        Assert.Equal("Admin", reply["senderRole"].GetString());
        Assert.Equal("Test Admin", reply["senderName"].GetString());
        Expect(await Post($"{Threads}/{id}/messages", new { body = "Thanks" }, colleague), 201);
        Expect(await Post($"{Threads}/{id}/messages", new { body = "  " }, colleague), 400);
        Expect(await Post($"{Threads}/{id}/messages", new { body = new string('m', 4001) }, colleague), 400);

        var detail = await Get($"{Threads}/{id}", rep);
        Expect(detail, 200);
        Assert.Equal(3, detail["messages"].GetArrayLength());
        Assert.Equal(3, detail["thread"].GetProperty("messageCount").GetInt32());

        // Students and evaluators have no support threads.
        var (uni, domain) = await CreatePartnerUniversity();
        Expect(await Get(Threads, await RegisterStudent(uni, domain)), 403);
        Expect(await Get(Threads, await AddEvaluator(company)), 403);
        Expect(await Get(Threads), 401);
    }

    [Fact]
    public async Task An_Admin_opens_a_thread_with_a_representative_and_assigns_it()
    {
        var company = await CreateCompany();
        var rep = await AddRepresentative(company);
        var admin = await Admin();

        Expect(await Post(Threads, new { subject = "S", body = "B" }, admin), 400, "Choose the representative");
        Expect(await Post(Threads, new { subject = "S", body = "B", representativeId = 99999 }, admin), 404);

        var opened = await Post(Threads, new { subject = "Your challenge", body = "Please fix the title.", representativeId = await RepresentativeId(company, rep) }, admin);
        Expect(opened, 201);
        var thread = opened["thread"];
        var id = thread.GetProperty("id").GetInt32();
        Assert.Equal(ApiFactory.AdminEmail, thread.GetProperty("openedByEmail").GetString());
        Assert.Equal(rep.Email, thread.GetProperty("representative").GetProperty("email").GetString());
        var adminId = thread.GetProperty("assignedAdmin").GetProperty("id").GetInt32();
        Assert.Equal([id], await Listed(rep));

        // Give it to another Admin, then take it back.
        var staff = await Post("/api/admin/staff", new { email = "second.admin@talentbridge.test", password = Password, name = "Second Admin", jobTitle = "Support" }, admin);
        Expect(staff, 201);
        var secondId = staff["id"].GetInt32();
        var given = await Put($"{Threads}/{id}/assign", new { adminId = secondId }, admin);
        Expect(given, 200);
        Assert.Equal("Second Admin", given["assignedAdmin"].GetProperty("name").GetString());
        Expect(await Put($"{Threads}/{id}/assign", new { adminId = 99999 }, admin), 404);
        var taken = await Put($"{Threads}/{id}/assign", new { }, admin);
        Expect(taken, 200);
        Assert.Equal(adminId, taken["assignedAdmin"].GetProperty("id").GetInt32());

        Expect(await Put($"{Threads}/{id}/assign", new { }, rep), 403);
        Expect(await Put($"{Threads}/99999/assign", new { }, admin), 404);
    }

    [Fact]
    public async Task Admins_close_and_reopen_threads()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var admin = await Admin();
        var id = await Open(rep, new { subject = "Done soon", body = "Question" });
        var other = await Open(rep, new { subject = "Still open", body = "Question" });

        Expect(await Put($"{Threads}/{id}/close", null, rep), 403);
        var closed = await Put($"{Threads}/{id}/close", null, admin);
        Expect(closed, 200);
        Assert.Equal("Closed", closed["status"].GetString());
        Assert.NotEqual(JsonValueKind.Null, closed["closedAt"].ValueKind);
        Expect(await Put($"{Threads}/{id}/close", null, admin), 409, "already closed");
        Expect(await Post($"{Threads}/{id}/messages", new { body = "One more" }, rep), 409, "closed");

        Assert.Equal([id], await Listed(rep, "?status=Closed"));
        Assert.Equal([other], await Listed(rep, "?status=Open"));
        Assert.Equal([id, other], await Listed(rep));

        Expect(await Put($"{Threads}/{id}/reopen", null, rep), 403);
        var reopened = await Put($"{Threads}/{id}/reopen", null, admin);
        Expect(reopened, 200);
        Assert.Equal("Open", reopened["status"].GetString());
        Assert.Equal(JsonValueKind.Null, reopened["closedAt"].ValueKind);
        Expect(await Put($"{Threads}/{id}/reopen", null, admin), 409, "not closed");
        Expect(await Post($"{Threads}/{id}/messages", new { body = "One more" }, rep), 201);
        Expect(await Put($"{Threads}/99999/close", null, admin), 404);
    }

    // ---------- REST: a university's threads (D55) ----------

    [Fact]
    public async Task A_university_thread_belongs_to_a_college_or_is_university_wide()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();
        var (otherUni, _) = await CreatePartnerUniversity();
        var foreignCollege = await CreateCollege(otherUni);

        // A college representative's thread is in their college; the other college does not see it.
        var mine = await Post(Threads, new { subject = "Lab access", body = "B" }, u.Rep1);
        Expect(mine, 201);
        Assert.Equal(u.C1, mine["thread"].GetProperty("college").GetProperty("id").GetInt32());
        var inC1 = mine["thread"].GetProperty("id").GetInt32();

        Expect(await Post(Threads, new { subject = "S", body = "B", collegeId = u.C2 }, u.Rep1), 403, "own college");
        Expect(await Post(Threads, new { subject = "S", body = "B", collegeId = u.C1, universityWide = true }, u.Rep1), 400, "not both");

        // University-wide: only the lead and Admins see it, also when a college representative opened it.
        var wide = await Post(Threads, new { subject = "Whole university", body = "B", universityWide = true }, u.Rep1);
        Expect(wide, 201);
        Assert.True(wide["thread"].GetProperty("universityWide").GetBoolean());
        var wideId = wide["thread"].GetProperty("id").GetInt32();

        // The lead opens university-wide by default, or in any of the university's colleges.
        var leads = await Post(Threads, new { subject = "From the lead", body = "B" }, u.Lead);
        Expect(leads, 201);
        Assert.True(leads["thread"].GetProperty("universityWide").GetBoolean());
        var leadWide = leads["thread"].GetProperty("id").GetInt32();
        var inC2 = await Open(u.Lead, new { subject = "For Business", body = "B", collegeId = u.C2 });
        Expect(await Post(Threads, new { subject = "S", body = "B", collegeId = foreignCollege }, u.Lead), 404);

        // An Admin's thread follows the named representative's rules.
        var byAdmin = await Post(Threads, new { subject = "From staff", body = "B", representativeId = await RepresentativeId(u.Id, u.Rep2) }, admin);
        Expect(byAdmin, 201);
        Assert.Equal(u.C2, byAdmin["thread"].GetProperty("college").GetProperty("id").GetInt32());
        var adminInC2 = byAdmin["thread"].GetProperty("id").GetInt32();

        Assert.Equal([inC1], await Listed(u.Rep1));
        Assert.Equal(new[] { inC2, adminInC2 }.Order().ToArray(), await Listed(u.Rep2));
        Assert.Equal(new[] { inC1, wideId, leadWide, inC2, adminInC2 }.Order().ToArray(), await Listed(u.Lead));
        Assert.Equal(new[] { inC1, wideId, leadWide, inC2, adminInC2 }.Order().ToArray(), await Listed(admin));
        Expect(await Get($"{Threads}/{inC1}", u.Rep2), 404);
        Expect(await Get($"{Threads}/{wideId}", u.Rep1), 404);
        Expect(await Post($"{Threads}/{inC1}/messages", new { body = "hi" }, u.Rep2), 404);
        Expect(await Post($"{Threads}/{inC1}/messages", new { body = "hi" }, u.Lead), 201);
    }

    [Fact]
    public async Task A_representative_reports_a_student_of_their_college()
    {
        var u = await SetUpUniversity();
        var engineering = await RegisterStudent(u.Id, u.Domain, "Lina Haddad", await AddMajor(u.C1, "Software Engineering"));
        var undecided = await RegisterStudent(u.Id, u.Domain, "Omar Saleh");
        var (otherUni, otherDomain) = await CreatePartnerUniversity();
        var outsider = await RegisterStudent(otherUni, otherDomain);

        var report = await Post(Threads, new { subject = "Cheating", body = "B", reportedStudentEmail = engineering.Email.ToUpperInvariant() }, u.Rep1);
        Expect(report, 201);
        var thread = report["thread"];
        Assert.Equal(u.C1, thread.GetProperty("college").GetProperty("id").GetInt32());
        Assert.Equal(engineering.Email, thread.GetProperty("reportedStudent").GetProperty("email").GetString());
        Assert.Equal("Lina Haddad", thread.GetProperty("reportedStudent").GetProperty("fullName").GetString());

        // A college representative only reports their own college's students; anyone else is "not found".
        Expect(await Post(Threads, new { subject = "S", body = "B", reportedStudentEmail = engineering.Email }, u.Rep2), 404, "college");
        Expect(await Post(Threads, new { subject = "S", body = "B", reportedStudentEmail = undecided.Email }, u.Rep1), 404, "college");
        Expect(await Post(Threads, new { subject = "S", body = "B", reportedStudentEmail = outsider.Email }, u.Lead), 404, "university");
        Expect(await Post(Threads, new { subject = "S", body = "B", reportedStudentEmail = "not-an-email" }, u.Lead), 400);

        // The student's college decides the scope.
        var noCollege = await Post(Threads, new { subject = "Late", body = "B", reportedStudentEmail = undecided.Email }, u.Lead);
        Expect(noCollege, 201);
        Assert.True(noCollege["thread"].GetProperty("universityWide").GetBoolean());
        Expect(await Post(Threads, new { subject = "S", body = "B", reportedStudentEmail = engineering.Email, collegeId = u.C2 }, u.Lead), 400, "student's college");
        Expect(await Post(Threads, new { subject = "S", body = "B", reportedStudentEmail = engineering.Email, universityWide = true }, u.Lead), 400, "student's college");
        var byLead = await Post(Threads, new { subject = "Again", body = "B", reportedStudentEmail = engineering.Email }, u.Lead);
        Expect(byLead, 201);
        Assert.Equal(u.C1, byLead["thread"].GetProperty("college").GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Threads_move_between_a_college_and_university_wide()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();
        var id = await Open(u.Rep1, new { subject = "Belongs higher up", body = "B" });

        Expect(await Put($"{Threads}/{id}/scope", new { collegeId = u.C2 }, u.Rep1), 403, "lead representative or an Admin");
        Expect(await Put($"{Threads}/{id}/scope", new { collegeId = (int?)null }, u.Rep2), 404);
        var up = await Put($"{Threads}/{id}/scope", new { collegeId = (int?)null }, u.Rep1);
        Expect(up, 200);
        Assert.True(up["universityWide"].GetBoolean());
        Assert.Null(CollegeOf(up));
        Expect(await Get($"{Threads}/{id}", u.Rep1), 404);

        Expect(await Put($"{Threads}/{id}/scope", new { collegeId = (int?)null }, u.Lead), 409, "already university-wide");
        var (otherUni, _) = await CreatePartnerUniversity();
        Expect(await Put($"{Threads}/{id}/scope", new { collegeId = await CreateCollege(otherUni) }, u.Lead), 404, "College not found");
        var down = await Put($"{Threads}/{id}/scope", new { collegeId = u.C2 }, u.Lead);
        Expect(down, 200);
        Assert.Equal(u.C2, CollegeOf(down));
        Expect(await Get($"{Threads}/{id}", u.Rep2), 200);
        Expect(await Put($"{Threads}/{id}/scope", new { collegeId = u.C2 }, admin), 409, "already in that college");
        var back = await Put($"{Threads}/{id}/scope", new { collegeId = u.C1 }, admin);
        Expect(back, 200);
        Assert.Equal(u.C1, CollegeOf(back));
        Expect(await Get($"{Threads}/{id}", u.Rep1), 200);

        var company = await AddRepresentative(await CreateCompany());
        var companyThread = await Open(company, new { subject = "S", body = "B" });
        Expect(await Put($"{Threads}/{companyThread}/scope", new { collegeId = (int?)null }, admin), 400, "university's threads");
    }

    // ---------- the live hub ----------

    /// <summary>A hub connection that records every event it hears.</summary>
    private sealed class HubClient(HubConnection connection) : IAsyncDisposable
    {
        private static readonly string[] ThreadEvents = ["MessageAdded", "ThreadUpdated", "ThreadListChanged", "ThreadOpened"];
        private readonly List<(string Name, JsonElement Data)> _events = [];
        private readonly SemaphoreSlim _arrived = new(0);

        public HubConnection Connection { get; } = connection;

        public HubClient Listen()
        {
            foreach (var name in ThreadEvents)
                Connection.On<JsonElement>(name, data => Add(name, data));
            Connection.On("AccessChanged", () => Add("AccessChanged", default));
            return this;
        }

        private void Add(string name, JsonElement data)
        {
            lock (_events) _events.Add((name, data.ValueKind == JsonValueKind.Undefined ? data : data.Clone()));
            _arrived.Release();
        }

        /// <summary>Waits for the next event of that name (and match), and takes it off the list.</summary>
        public async Task<JsonElement> Next(string name, Func<JsonElement, bool>? match = null)
        {
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (true)
            {
                lock (_events)
                {
                    var i = _events.FindIndex(e => e.Name == name && (match is null || match(e.Data)));
                    if (i >= 0)
                    {
                        var found = _events[i].Data;
                        _events.RemoveAt(i);
                        return found;
                    }
                }
                var left = deadline - DateTime.UtcNow;
                if (left <= TimeSpan.Zero)
                    throw new Xunit.Sdk.XunitException($"No {name} event arrived.");
                await _arrived.WaitAsync(left);
            }
        }

        /// <summary>Gives pushes a moment to arrive, then checks none of that name came.</summary>
        public async Task None(string name)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            lock (_events)
                Assert.DoesNotContain(_events, e => e.Name == name);
        }

        /// <summary>Forgets the events heard so far.</summary>
        public void Clear()
        {
            lock (_events) _events.Clear();
        }

        public async ValueTask DisposeAsync() => await Connection.DisposeAsync();
    }

    private async Task<HubClient> Connect(Session who)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Api.Server.BaseAddress, "hubs/support"), options =>
            {
                // WebSockets as a browser uses them: no negotiate round trip, the token in the query string.
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.WebSocketFactory = async (context, ct) =>
                {
                    var uri = new UriBuilder(context.Uri) { Query = "access_token=" + Uri.EscapeDataString(who.AccessToken) }.Uri;
                    return await Api.Server.CreateWebSocketClient().ConnectAsync(uri, ct);
                };
            })
            .Build();
        var client = new HubClient(connection).Listen();
        await connection.StartAsync();
        return client;
    }

    private static int Id(JsonElement thread) => thread.GetProperty("id").GetInt32();

    [Fact]
    public async Task The_hub_takes_the_access_token_from_the_query_string()
    {
        var rep = await AddRepresentative(await CreateCompany());
        var (uni, domain) = await CreatePartnerUniversity();
        var student = await RegisterStudent(uni, domain);
        const string negotiate = "/hubs/support/negotiate?negotiateVersion=1";

        Expect(await Post(negotiate), 401);
        Expect(await Post($"{negotiate}&access_token={rep.AccessToken}"), 200);
        Expect(await Post($"{negotiate}&access_token={student.AccessToken}"), 403);
        Expect(await Post($"/api/support/threads?access_token={rep.AccessToken}", new { subject = "S", body = "B" }), 401);
    }

    [Fact]
    public async Task The_hub_pushes_threads_and_messages_to_those_who_can_see_them()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();
        await using var adminHub = await Connect(admin);
        await using var leadHub = await Connect(u.Lead);
        await using var rep1Hub = await Connect(u.Rep1);
        await using var rep2Hub = await Connect(u.Rep2);

        // A new thread reaches the inboxes of Admins, the lead and its college, not the other college.
        var id = await Open(u.Rep1, new { subject = "Lab access", body = "Please help" });
        Assert.Equal(id, Id(await adminHub.Next("ThreadOpened")));
        Assert.Equal(id, Id(await leadHub.Next("ThreadOpened")));
        Assert.Equal(id, Id(await rep1Hub.Next("ThreadOpened")));
        await rep2Hub.None("ThreadOpened");

        await adminHub.Connection.InvokeAsync("JoinThread", id);
        await rep1Hub.Connection.InvokeAsync("JoinThread", id);
        var refused = await Assert.ThrowsAsync<HubException>(() => rep2Hub.Connection.InvokeAsync("JoinThread", id));
        Assert.Contains("Thread not found", refused.Message);

        // A message sent through the hub is stored and pushed to the thread's group.
        var sent = await rep1Hub.Connection.InvokeAsync<JsonElement>("SendMessage", id, "  Any news? ");
        Assert.Equal("Any news?", sent.GetProperty("body").GetString());
        var heard = await adminHub.Next("MessageAdded");
        Assert.Equal(sent.GetProperty("id").GetInt32(), heard.GetProperty("id").GetInt32());
        Assert.Equal(u.Rep1.Email, heard.GetProperty("senderEmail").GetString());
        var empty = await Assert.ThrowsAsync<HubException>(() => rep1Hub.Connection.InvokeAsync<JsonElement>("SendMessage", id, " "));
        Assert.Contains("cannot be empty", empty.Message);

        // A message sent over REST is pushed all the same; the inbox list hears of the activity.
        Expect(await Post($"{Threads}/{id}/messages", new { body = "Fixed now." }, admin), 201);
        Assert.Equal("Fixed now.", (await rep1Hub.Next("MessageAdded", m => m.GetProperty("senderRole").GetString() == "Admin")).GetProperty("body").GetString());
        await leadHub.Next("ThreadListChanged", t => Id(t) == id);

        // Closing is pushed to the thread; a closed thread takes no more messages.
        Expect(await Put($"{Threads}/{id}/close", null, admin), 200);
        Assert.Equal("Closed", (await rep1Hub.Next("ThreadUpdated", t => t.GetProperty("status").GetString() == "Closed")).GetProperty("status").GetString());
        var closed = await Assert.ThrowsAsync<HubException>(() => rep1Hub.Connection.InvokeAsync<JsonElement>("SendMessage", id, "Wait"));
        Assert.Contains("closed", closed.Message);

        // Leaving a thread stops its messages.
        Expect(await Put($"{Threads}/{id}/reopen", null, admin), 200);
        await rep1Hub.Connection.InvokeAsync("LeaveThread", id);
        rep1Hub.Clear();
        Expect(await Post($"{Threads}/{id}/messages", new { body = "Bye" }, admin), 201);
        await adminHub.Next("MessageAdded", m => m.GetProperty("body").GetString() == "Bye");
        await rep1Hub.None("MessageAdded");
    }

    [Fact]
    public async Task Moving_a_thread_or_a_representative_changes_live_access()
    {
        var u = await SetUpUniversity();
        var admin = await Admin();
        await using var rep1Hub = await Connect(u.Rep1);
        await using var rep2Hub = await Connect(u.Rep2);

        var id = await Open(u.Rep1, new { subject = "Moving", body = "B" });
        await rep1Hub.Next("ThreadOpened");
        await rep1Hub.Connection.InvokeAsync("JoinThread", id);

        // The lead moves the thread to the other college: the old inbox drops it, the new one gains it.
        Expect(await Put($"{Threads}/{id}/scope", new { collegeId = u.C2 }, u.Lead), 200);
        Assert.Equal(u.C2, (await rep2Hub.Next("ThreadListChanged", t => Id(t) == id)).GetProperty("college").GetProperty("id").GetInt32());
        await rep1Hub.Next("ThreadListChanged", t => Id(t) == id);
        rep1Hub.Clear();
        Expect(await Post($"{Threads}/{id}/messages", new { body = "After the move" }, admin), 201);
        await rep1Hub.None("MessageAdded");
        await rep2Hub.Connection.InvokeAsync("JoinThread", id);

        // Moving the representative to the other college regroups their live connection.
        var rep2Id = await RepresentativeId(u.Id, u.Rep2);
        Expect(await Put($"/api/organizations/{u.Id}/representatives/{rep2Id}/college", new { collegeId = u.C1 }, admin), 200);
        await rep2Hub.Next("AccessChanged");
        rep2Hub.Clear();
        Expect(await Post($"{Threads}/{id}/messages", new { body = "After the rep moved" }, admin), 201);
        await rep2Hub.None("MessageAdded");
        var inC1 = await Open(u.Lead, new { subject = "For Engineering", body = "B", collegeId = u.C1 });
        Assert.Equal(inC1, Id(await rep2Hub.Next("ThreadOpened")));

        Assert.Equal(inC1, Id(await rep1Hub.Next("ThreadOpened")));

        // A disabled account is cut off at once: it hears no more threads, and its next call fails.
        Expect(await Post($"/api/admin/accounts/{u.Rep1.Email}/disable", null, admin), 200);
        await rep1Hub.Next("AccessChanged");
        rep1Hub.Clear();
        await Open(u.Lead, new { subject = "After disabling", body = "B", collegeId = u.C1 });
        await rep2Hub.Next("ThreadOpened");
        await rep1Hub.None("ThreadOpened");
        await Assert.ThrowsAnyAsync<Exception>(() => rep1Hub.Connection.InvokeAsync("JoinThread", inC1));
    }
}
