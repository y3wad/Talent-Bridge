using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using backend.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Tests.Infrastructure;

/// <summary>A logged-in caller: the access token is sent with each request.</summary>
public record Session(string Email, string Password, string AccessToken, string RefreshToken, string Role);

/// <summary>An HTTP answer with its JSON body already read.</summary>
public record Answer(HttpStatusCode Status, JsonElement Json, string Text)
{
    public int Code => (int)Status;
    public string? Title => Json.ValueKind == JsonValueKind.Object && Json.TryGetProperty("title", out var t) ? t.GetString() : null;
    public JsonElement this[string name] => Json.GetProperty(name);
    public override string ToString() => $"{Code} {Text}";
}

/// <summary>
/// Base for the API tests (D61). Every test starts from an empty database with only the seeded Admin and categories,
/// and default AI fakes. Tests share one in-memory API and run one at a time.
/// </summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTest(ApiFactory api) : IAsyncLifetime
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    protected ApiFactory Api { get; } = api;
    private int _counter;

    public virtual Task InitializeAsync() => Api.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>A unique suffix for names and emails within the test.</summary>
    protected string Unique(string prefix) => $"{prefix}{Interlocked.Increment(ref _counter)}";

    // ---------- requests ----------
    protected Task<Answer> Get(string url, Session? as_ = null) => Send(HttpMethod.Get, url, as_, null);
    protected Task<Answer> Post(string url, object? body = null, Session? as_ = null) => Send(HttpMethod.Post, url, as_, body);
    protected Task<Answer> Put(string url, object? body = null, Session? as_ = null) => Send(HttpMethod.Put, url, as_, body);
    protected Task<Answer> Delete(string url, Session? as_ = null) => Send(HttpMethod.Delete, url, as_, null);

    protected async Task<Answer> Send(HttpMethod method, string url, Session? as_, object? body, string? bearer = null)
    {
        using var client = Api.CreateClient();
        using var request = new HttpRequestMessage(method, url);
        var token = bearer ?? as_?.AccessToken;
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is HttpContent content)
            request.Content = content;
        else if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);
        using var response = await client.SendAsync(request);
        return await Read(response);
    }

    internal static async Task<Answer> Read(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        var json = default(JsonElement);
        if (!string.IsNullOrWhiteSpace(text))
        {
            try { json = JsonDocument.Parse(text).RootElement.Clone(); }
            catch (JsonException) { }
        }
        return new Answer(response.StatusCode, json, text);
    }

    internal static void Expect(Answer answer, int code)
    {
        if (answer.Code != code)
            throw new Xunit.Sdk.XunitException($"Expected HTTP {code} but got {answer}");
    }

    internal static void Expect(Answer answer, int code, string titleContains)
    {
        Expect(answer, code);
        Assert.Contains(titleContains, answer.Title ?? answer.Text, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- accounts ----------
    protected async Task<Answer> LoginRaw(string email, string password) =>
        await Post("/api/auth/login", new { email, password });

    protected async Task<Session> Login(string email, string password)
    {
        var answer = await LoginRaw(email, password);
        Expect(answer, 200);
        return new Session(email, password, answer["accessToken"].GetString()!, answer["refreshToken"].GetString()!, answer["role"].GetString()!);
    }

    /// <summary>
    /// Moves a swapped refresh token's swap into the past, so that its grace window (D94, 10 seconds) runs out without waiting.
    /// </summary>
    protected async Task MoveSwapBack(string refreshToken, TimeSpan by)
    {
        var hash = backend.Auth.TokenService.HashRefreshToken(refreshToken);
        await using var db = Api.CreateDb();
        Assert.Equal(1, await db.RefreshTokens.Where(t => t.TokenHash == hash && t.ReplacedByTokenId != null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, t => t.RevokedAt - by)));
    }

    protected Task<Session> Admin() => Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    internal const string Password = "Valid-Passw0rd-1!";

    private static readonly EmailProofs Proofs = new(
        Options.Create(new JwtOptions { Issuer = "TalentBridge", Audience = "TalentBridge", SigningKey = ApiFactory.SigningKey }),
        Options.Create(new EmailCodeOptions()), TimeProvider.System);

    /// <summary>
    /// The proof that an address was confirmed (D100), without the code: for the tests of everything after it.
    /// EmailConfirmationTests goes the whole way, email and code included.
    /// </summary>
    protected static string ProofOf(string email) => Proofs.Create(email).Token;

    /// <summary>Creates an organization as the seeded Admin and returns its id.</summary>
    protected async Task<int> CreateOrganization(string type = "Company", bool isPartner = false, string? emailDomain = null, string? name = null)
    {
        var admin = await Admin();
        var answer = await Post("/api/organizations", new { name = name ?? Unique(type + " "), type, city = "Amman", isPartner, emailDomain }, admin);
        Expect(answer, 201);
        return answer["id"].GetInt32();
    }

    protected Task<int> CreateCompany(string? name = null) => CreateOrganization("Company", false, null, name);

    protected async Task<(int Id, string Domain)> CreatePartnerUniversity(string? name = null)
    {
        var domain = Unique("uni") + ".test";
        return (await CreateOrganization("University", true, domain, name), domain);
    }

    /// <summary>Adds a representative to an organization as the seeded Admin and logs them in.</summary>
    protected async Task<Session> AddRepresentative(int organizationId, string? email = null, bool isLead = false, int? collegeId = null)
    {
        var admin = await Admin();
        email ??= Unique("rep") + "@company.test";
        var answer = await Post($"/api/organizations/{organizationId}/representatives",
            new { email, password = Password, name = "Rep " + email, isLead, collegeId }, admin);
        Expect(answer, 201);
        return await Login(email, Password);
    }

    /// <summary>Adds an evaluator to an organization (as the seeded Admin unless <paramref name="by"/> is given) and logs them in (D63). A university's evaluator needs a college (D64).</summary>
    protected async Task<Session> AddEvaluator(int organizationId, Session? by = null, string? email = null, int? collegeId = null)
    {
        by ??= await Admin();
        email ??= Unique("evaluator") + "@company.test";
        var answer = await Post($"/api/organizations/{organizationId}/evaluators",
            new { email, password = Password, name = "Evaluator " + email, collegeId }, by);
        Expect(answer, 201);
        return await Login(email, Password);
    }

    /// <summary>Adds a college to a university as the seeded Admin and returns its id (D55).</summary>
    protected async Task<int> CreateCollege(int universityId, string? name = null)
    {
        var answer = await Post($"/api/universities/{universityId}/colleges", new { name = name ?? Unique("College ") }, await Admin());
        Expect(answer, 201);
        return answer["id"].GetInt32();
    }

    /// <summary>Registers a student of a partner university and logs them in.</summary>
    protected async Task<Session> RegisterStudent(int universityId, string domain, string? name = null, int? majorId = null)
    {
        var email = $"{Unique("student")}@{domain}";
        var answer = await Post("/api/auth/register", new { email, password = Password, fullName = name ?? "Student " + email, organizationId = universityId, emailProof = ProofOf(email), majorId });
        Expect(answer, 201);
        return await Login(email, Password);
    }

    // ---------- challenges ----------
    /// <summary>A challenge body that passes the template rules (D41).</summary>
    protected object ChallengeBody(string? title = null, string visibility = "Public", int? targetUniversityId = null,
        DateTime? deadline = null, string[]? skills = null, int? minTeamSize = null, int? maxTeamSize = null) => new
    {
        title = title ?? Unique("Inventory dashboard "),
        description = "Build a web dashboard that shows the stock of our three warehouses in real time, warns the team "
            + "when an item runs low, and lets managers export weekly reports. The current spreadsheets are updated by "
            + "hand and often wrong, so the team needs one reliable place to see what is in stock and what to order.",
        goals = "Give warehouse managers one reliable view of stock levels so they can order on time and avoid shortages.",
        objectives = new[] { "Show live stock levels for each warehouse", "Warn the team before an item runs out" },
        deliverables = new[] { "Working web dashboard", "Source code with setup guide" },
        evaluationCriteria = new[] { "Accuracy of stock figures", "Ease of use for managers" },
        visibility,
        targetUniversityId,
        deadline = (deadline ?? DateTime.UtcNow.AddDays(30)).ToString("O"),
        skills = skills ?? ["Web development", "Databases"],
        difficulty = (string?)null,
        estimatedHours = (int?)null,
        minTeamSize,
        maxTeamSize
    };

    protected async Task<Answer> PostChallenge(Session poster, object? body = null) =>
        await Post("/api/challenges", body ?? ChallengeBody(), poster);

    protected async Task<Guid> CreateOpenChallenge(Session poster, object? body = null)
    {
        var answer = await PostChallenge(poster, body);
        Expect(answer, 201);
        Assert.Equal("Open", answer["status"].GetString());
        return answer["id"].GetGuid();
    }

    /// <summary>A company's challenge for one university, accepted by its lead (D135), or by the seeded Admin while it has none.</summary>
    protected async Task<Guid> CreateCollaboration(Session poster, object body, Session? lead = null)
    {
        var asked = await PostChallenge(poster, body);
        Expect(asked, 201);
        Assert.Equal("PendingUniversity", asked["status"].GetString());
        var id = asked["id"].GetGuid();
        Expect(await Post($"/api/challenges/{id}/collaboration/accept", new { revision = 1 }, lead ?? await Admin()), 200);
        return id;
    }

    /// <summary>Moves a challenge's deadline into the past directly in the test database.</summary>
    protected async Task EndByDeadline(Guid challengeId)
    {
        await using var db = Api.CreateDb();
        await db.Challenges.Where(c => c.Id == challengeId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Deadline, DateTime.UtcNow.AddMinutes(-1)));
    }

    // ---------- teams and submissions ----------
    /// <summary>The leader forms a team for the challenge; each member is invited and accepts.</summary>
    protected async Task<Guid> CreateTeam(Session leader, Guid challengeId, params Session[] members)
    {
        var team = await Post($"/api/challenges/{challengeId}/teams", new { name = Unique("Team ") }, leader);
        Expect(team, 201);
        var teamId = team["id"].GetGuid();
        foreach (var member in members)
        {
            var invitation = await Post($"/api/teams/{teamId}/invitations", new { email = member.Email }, leader);
            Expect(invitation, 201);
            Expect(await Post($"/api/invitations/{invitation["id"].GetInt32()}/accept", null, member), 200);
        }
        return teamId;
    }

    protected async Task<int> Submit(Session member, Guid challengeId, Guid teamId, string url = "https://example.com/solution")
    {
        var answer = await Post($"/api/challenges/{challengeId}/submissions", new { teamId, solutionUrl = url }, member);
        Expect(answer, 201);
        return answer["id"].GetInt32();
    }
}
