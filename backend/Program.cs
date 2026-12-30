using System.Text;
using System.Text.Json.Serialization;
using backend.Ai;
using backend.Auth;
using backend.Challenges;
using backend.Email;
using backend.Evaluations;
using backend.JobOffers;
using backend.Notifications;
using backend.Pictures;
using backend.Statistics;
using backend.Students;
using backend.Submissions;
using backend.Teams;
using backend.Storage;
using backend.Verification;
using backend.Universities;
using backend.Organizations;
using backend.Support;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using backend.Common;
using backend.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// The server's commands (D86, D100) take their own arguments; the web host gets none of them.
var command = args.Length > 0 && args[0] is TwoFactorCommand.Name or TestEmailCommand.Name or CheckEmailServerCommand.Name ? args : null;
var builder = WebApplication.CreateBuilder(command is null ? args : []);

// Secrets come from user secrets in development and from environment variables in production (D75); never commit them.
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "Connection string 'Default' is missing. In development: dotnet user-secrets set \"ConnectionStrings:Default\" \"Host=localhost;Port=5432;Database=talentbridge;Username=postgres;Password=YOUR_PASSWORD\". " +
        "In production: set the ConnectionStrings__Default environment variable.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// ---------- Authentication: JWT access tokens + rotated refresh tokens ----------
var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience))
    throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must be set in appsettings.json.");
if (Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32)
    throw new InvalidOperationException(
        "Jwt:SigningKey is missing or shorter than 32 bytes. In development: dotnet user-secrets set \"Jwt:SigningKey\" \"<at least 32 random characters>\". " +
        "In production: set the Jwt__SigningKey environment variable.");
if (jwt.AccessTokenMinutes <= 0 || jwt.RefreshTokenDays <= 0)
    throw new InvalidOperationException("Jwt:AccessTokenMinutes and Jwt:RefreshTokenDays must be positive.");
if (jwt.RefreshReuseGraceSeconds is < 0 or > JwtOptions.MaxRefreshReuseGraceSeconds)
    throw new InvalidOperationException(
        $"Jwt:RefreshReuseGraceSeconds must be from 0 (off) to {JwtOptions.MaxRefreshReuseGraceSeconds}; a longer window would hide the use of a stolen refresh token.");

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<StaffService>();
builder.Services.AddHostedService<RefreshTokenCleanup>(); // D106

// ---------- Two-factor authentication (D86) ----------
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.Configure<TwoFactorOptions>(builder.Configuration.GetSection(TwoFactorOptions.SectionName));
var twoFactorPolicy = new TwoFactorPolicy(Microsoft.Extensions.Options.Options.Create(
    builder.Configuration.GetSection(TwoFactorOptions.SectionName).Get<TwoFactorOptions>() ?? new TwoFactorOptions())); // a wrong role stops the startup
builder.Services.AddSingleton(twoFactorPolicy);
builder.Services.AddSingleton<TwoFactorTokens>();
builder.Services.AddSingleton<TotpService>();
builder.Services.AddSingleton<TwoFactorAttemptLimiter>();
builder.Services.AddScoped<TwoFactorResetRules>(); // D108
builder.Services.AddScoped<TwoFactorService>();
builder.Services.AddScoped<PasswordChangeService>(); // D92

// ---------- Email, and the codes that confirm a new address (D100) or allow a new password (D103) ----------
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
builder.Services.Configure<EmailCodeOptions>(builder.Configuration.GetSection(EmailCodeOptions.SectionName));
builder.Services.AddSingleton<IEmailSender, EmailSender>();
builder.Services.AddSingleton<EmailProofs>();
builder.Services.AddSingleton<EmailCodeLimiter>();
builder.Services.AddScoped<EmailCodeService>();
builder.Services.AddHostedService<EmailCodeCleanup>();
builder.Services.AddSingleton<BackgroundEmails>();
builder.Services.AddHostedService(services => services.GetRequiredService<BackgroundEmails>());
builder.Services.AddScoped<PasswordResetService>(); // D103
builder.Services.AddScoped<TwoFactorResetService>(); // D108
builder.Services.AddHostedService<TwoFactorResetWorker>();
builder.Services.AddScoped<OutgoingEmailService>(); // D104: emails that wait for their turn
builder.Services.AddHostedService<OutgoingEmailWorker>();

// ---------- Notifications on the site (D104) ----------
builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection(NotificationOptions.SectionName));
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<NotificationUpkeep>();
builder.Services.AddHostedService<NotificationUpkeepWorker>();

// The keys that encrypt the 2FA secrets. Outside Development they must be in a writable, persistent folder that is
// backed up: losing it makes every stored secret unreadable and locks every user out of 2FA.
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!builder.Environment.IsDevelopment())
    StartupChecks.RequireWritableFolder(keysPath, "DataProtection:KeysPath",
        "for the Data Protection keys that encrypt the two-factor secrets, on a persistent volume and in the backups");
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("TalentBridge");
if (!string.IsNullOrWhiteSpace(keysPath))
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(Path.GetFullPath(keysPath)));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = TokenService.CreateSigningKey(jwt.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = AuthClaims.Email,
            RoleClaimType = AuthClaims.Role,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        options.Events = new JwtBearerEvents
        {
            // Browsers cannot set headers on WebSocket requests, so the hub accepts the access token in the query string.
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments(SupportHub.Path))
                    context.Token = token;
                return Task.CompletedTask;
            },
            // A disabled account is blocked at once: every authenticated request checks Accounts.IsActive. A role that
            // must use 2FA is blocked the same way until it is set up (D86).
            OnTokenValidated = async context =>
            {
                var email = context.Principal?.FindFirst(AuthClaims.Email)?.Value;
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var account = email is null ? null : await db.Accounts.AsNoTracking()
                    .Where(a => a.Email == email)
                    .Select(a => new { a.IsActive, a.Role, TwoFactorOn = a.TwoFactorEnabledAt != null })
                    .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
                if (account is null || !account.IsActive)
                    context.Fail("Account is disabled or no longer exists.");
                else if (!account.TwoFactorOn && twoFactorPolicy.IsRequired(account.Role))
                    context.Fail("Two-factor authentication must be set up first.");
            }
        };
    })
    // The 2FA step tokens (D86): their own audience, accepted only where an endpoint names this scheme, and only
    // while the password they were given for is still the account's password (D94).
    .AddJwtBearer(TwoFactorTokens.Scheme, options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = TwoFactorTokens.Audience(jwt.Audience),
            IssuerSigningKey = TokenService.CreateSigningKey(jwt.SigningKey),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = AuthClaims.Email,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var email = context.Principal?.FindFirst(AuthClaims.Email)?.Value;
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var account = email is null ? null : await db.Accounts.AsNoTracking()
                    .Where(a => a.Email == email)
                    .Select(a => new { a.IsActive, a.PasswordHash })
                    .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
                var stamps = context.HttpContext.RequestServices.GetRequiredService<TwoFactorTokens>();
                if (account is null || !account.IsActive)
                    context.Fail("Account is disabled or no longer exists.");
                else if (context.Principal!.FindFirst(TwoFactorTokens.PasswordClaim)?.Value != stamps.PasswordStamp(account.PasswordHash))
                    context.Fail("The password changed since this token was issued.");
            }
        };
    });
builder.Services.AddAuthorization();

// ---------- Challenges and the AI service ----------
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
builder.Services.AddHttpClient<IAiService, HttpAiService>((services, client) =>
{
    var ai = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(ai.BaseUrl))
        client.BaseAddress = new Uri(ai.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(Math.Max(1, ai.TimeoutSeconds));
});
builder.Services.AddScoped<ViewerResolver>();
builder.Services.AddScoped<ChallengeService>();
builder.Services.AddScoped<AiIndexSync>();
builder.Services.AddHostedService<AiIndexSyncWorker>();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<SkillService>(); // D102
builder.Services.AddScoped<StudentProfileService>();
builder.Services.AddScoped<TeamService>();
builder.Services.AddScoped<SubmissionService>();
builder.Services.AddScoped<EvaluationService>();
builder.Services.AddScoped<RewardService>();
builder.Services.AddScoped<JobOfferService>();

// ---------- Numbers for the home pages (D105), kept for a minute ----------
builder.Services.AddMemoryCache();
builder.Services.AddScoped<StatisticsService>();

// ---------- Student ID verification (flow 9): private file storage, retention job, rate limit ----------
builder.Services.Configure<FileStorageOptions>(builder.Configuration.GetSection(FileStorageOptions.SectionName));
builder.Services.Configure<VerificationOptions>(builder.Configuration.GetSection(VerificationOptions.SectionName));
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
builder.Services.Configure<IdVerificationAiOptions>(builder.Configuration.GetSection(IdVerificationAiOptions.SectionName));
// The ID verification AI is a separate service from the text AI above (D53).
builder.Services.AddHttpClient<IIdVerificationAi, HttpIdVerificationAi>((services, client) =>
{
    var idAi = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<IdVerificationAiOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(idAi.BaseUrl))
        client.BaseAddress = new Uri(idAi.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(Math.Max(1, idAi.TimeoutSeconds));
});
builder.Services.AddSingleton<ApplicationRateLimiter>();

// ---------- Profile photos and backgrounds (D124), apart from the ID images ----------
builder.Services.Configure<PictureOptions>(builder.Configuration.GetSection(PictureOptions.SectionName));
builder.Services.AddSingleton<PictureFiles>();
builder.Services.AddSingleton<PictureTickets>();
builder.Services.AddSingleton<PictureUploadLimiter>();
builder.Services.AddScoped<PictureService>();
builder.Services.AddHostedService<PictureCleanup>();

// ---------- Health (D77): GET /health; the database decides, the AI services only report Degraded ----------
builder.Services.AddTalentBridgeHealth(builder.Configuration);
builder.Services.AddScoped<UniversityService>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<CollegeService>();
builder.Services.AddScoped<MajorTransferService>();

// ---------- Support threads (flow 11): REST plus the real-time SignalR hub ----------
builder.Services.AddScoped<SupportService>();
builder.Services.AddSingleton<SupportConnections>();
builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddScoped<VerificationService>();
builder.Services.AddHostedService<ProofRetentionService>();
var verification = builder.Configuration.GetSection(VerificationOptions.SectionName).Get<VerificationOptions>() ?? new VerificationOptions();
// Login, refresh and registration (D70, D82): per-IP policies here, per-email limits in AuthAttemptLimiter.
builder.Services.Configure<AuthRateLimitOptions>(builder.Configuration.GetSection(AuthRateLimitOptions.SectionName));
builder.Services.AddSingleton<AuthAttemptLimiter>();
var authLimits = builder.Configuration.GetSection(AuthRateLimitOptions.SectionName).Get<AuthRateLimitOptions>() ?? new AuthRateLimitOptions();
var trustedNetworks = authLimits.ParseTrustedNetworks();
static RateLimitPartition<string> PerAddress(HttpContext context, int permits, int windowMinutes) =>
    RateLimitPartition.GetFixedWindowLimiter(
        AuthRateLimitPolicies.ClientAddress(context)?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, permits),
            Window = TimeSpan.FromMinutes(Math.Max(1, windowMinutes)),
            QueueLimit = 0
        });
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthRateLimitPolicies.Login, context => PerAddress(context, authLimits.LoginPerIp, authLimits.LoginPerIpWindowMinutes));
    // Addresses in a trusted network (for example a partner campus) register with their own, higher limit.
    // The email code before it and a forgotten password have the same numbers, each step with a counter of its own (D100, D103).
    // Two-factor authentication reset by email, too (D108).
    foreach (var policy in new[] { AuthRateLimitPolicies.Register, AuthRateLimitPolicies.EmailCode, AuthRateLimitPolicies.EmailCodeConfirm,
                 AuthRateLimitPolicies.PasswordReset, AuthRateLimitPolicies.PasswordResetConfirm,
                 AuthRateLimitPolicies.TwoFactorReset, AuthRateLimitPolicies.TwoFactorResetConfirm })
        options.AddPolicy(policy, context =>
            AuthRateLimitPolicies.ClientAddress(context) is { } address && trustedNetworks.Any(n => n.Contains(address))
                ? PerAddress(context, authLimits.RegisterPerTrustedIp, authLimits.RegisterWindowMinutes)
                : PerAddress(context, authLimits.RegisterPerIp, authLimits.RegisterWindowMinutes));
    options.AddPolicy(AuthRateLimitPolicies.Refresh, context => PerAddress(context, authLimits.RefreshPerIp, authLimits.RefreshWindowMinutes));
    options.AddPolicy(AuthRateLimitPolicies.Password, context => PerAddress(context, authLimits.PasswordPerIp, authLimits.PasswordWindowMinutes));
    options.AddPolicy(HealthEndpoint.RateLimitPolicy, context => PerAddress(context, authLimits.HealthPerIp, authLimits.HealthWindowMinutes));
    // Anonymous uploads: a wide per-IP guard (campus networks share addresses); the per-email limit is in VerificationService.
    options.AddPolicy(backend.Controllers.VerificationsController.ApplyRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, verification.ApplyPerIpLimit),
                Window = TimeSpan.FromMinutes(Math.Max(1, verification.ApplyWindowMinutes)),
                QueueLimit = 0
            }));
    options.OnRejected = async (context, ct) =>
    {
        var response = context.HttpContext.Response;
        TimeSpan? retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : null;
        var policy = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        RateLimitAnswers.SetRetryAfter(response, retryAfter);
        // Same writer as every other error, so the answer carries a trace id too (D72).
        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = RateLimitAnswers.ForAddress(policy, retryAfter)
            }
        });
    };
});

// Errors answer ProblemDetails with a trace id; unexpected exceptions are logged, never shown (D72).
builder.Services.AddTalentBridgeErrors();

// Every log entry is redacted: tokens, emails, file paths and exception text (D73).
builder.Services.AddTalentBridgeLogRedaction();

// HSTS (D74): max-age from Hsts:MaxAgeDays, a year by default (ASP.NET Core's own default is 30 days); subdomains
// are not included, nor preloading. A first deployment uses 7 days until HTTPS has proved stable.
var hstsMaxAgeDays = builder.Configuration.GetValue<int?>("Hsts:MaxAgeDays") ?? 365;
if (hstsMaxAgeDays < 1)
    throw new InvalidOperationException("Hsts:MaxAgeDays must be 1 or more.");
builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(hstsMaxAgeDays));

// Behind a reverse proxy: the client's address and scheme, trusted only from the configured proxies (D71).
builder.Services.AddTalentBridgeForwardedHeaders(builder.Configuration);

// Browsers may call the API and the hub only from the configured client origins (D69).
builder.Services.AddTalentBridgeCors(builder.Configuration);

// Enums are read and written as their names ("Public", "Open"), as stored in the database.
builder.Services.AddControllers(o => o.Filters.Add<ShownPhotos>()) // the photos in every answer that shows people (D124)
    .ConfigureApiBehaviorOptions(TooLargeRequests.Configure)
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// OpenAPI document with the JWT bearer scheme; served with Swagger UI in development only (D61).
builder.Services.AddTalentBridgeOpenApi();

// Outside Development: the folders for the ID images and for the profile pictures must be set and writable, or the startup
// stops (D85), and they must not be the same (D124).
if (!builder.Environment.IsDevelopment())
{
    var (idImages, pictures) = (builder.Configuration["FileStorage:RootPath"], builder.Configuration["Pictures:RootPath"]);
    StartupChecks.RequireWritableFolder(idImages, "FileStorage:RootPath",
        "for student ID images, outside the web root and the app folder, on a persistent volume");
    StartupChecks.RequireWritableFolder(pictures, "Pictures:RootPath",
        "for the profile pictures, outside the web root and the app folder, on a persistent volume");
    if (Path.GetFullPath(idImages!) == Path.GetFullPath(pictures!))
        throw new InvalidOperationException("Pictures:RootPath must not be the folder of the ID images (FileStorage:RootPath). Set the Pictures__RootPath environment variable to another folder.");
}

var app = builder.Build();

// Break-glass (D86): `dotnet backend.dll reset-2fa <email>` in a shell on the server resets that account's 2FA and
// exits without starting the web server. No HTTP request can reach this path.
// `send-test-email <address>` sends a test email the same way (D100), and `check-email-server` only signs in to the
// mail server (D122).
if (command is not null)
    return command[0] switch
    {
        TestEmailCommand.Name => await TestEmailCommand.RunAsync(app.Services, command, Console.Out),
        CheckEmailServerCommand.Name => await CheckEmailServerCommand.RunAsync(ActivatorUtilities.CreateInstance<EmailSender>(app.Services), command, Console.Out),
        _ => await TwoFactorCommand.RunAsync(app.Services, command, Console.Out)
    };

StartupChecks.CheckEmail(app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailOptions>>().Value,
    app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<EmailCodeOptions>>().Value, app.Environment.IsDevelopment(), app.Logger);

// Outside Development: settings still open as for development are warned about, not refused (D85).
if (!app.Environment.IsDevelopment())
{
    StartupChecks.WarnAboutOpenSettings(app.Configuration, app.Logger);
    if (!twoFactorPolicy.IsRequired(backend.Models.AccountRole.Admin))
        app.Logger.LogWarning("TwoFactor:RequiredRoles does not include Admin: Admins can sign in with a password alone (D86).");
    if (app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TwoFactorOptions>>().Value.ResetWait is var wait && wait < TimeSpan.FromHours(24))
        app.Logger.LogWarning("TwoFactor:ResetWait is only {Wait}: the owner of an account has little time to cancel a two-factor reset (D108).", wait);
}

await AdminSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);
await CategorySeeder.SeedAsync(app.Services, app.Logger);
await SkillSeeder.SeedAsync(app.Services, app.Logger); // D102

// Configure the HTTP request pipeline.
// First: everything after it (HTTPS redirection, CORS, the per-IP rate limits) sees the real client address and scheme.
app.UseForwardedHeaders();
// Outside Development: exceptions and bodiless error codes become ProblemDetails with a trace id (D72).
app.UseTalentBridgeErrors();
// Outside Development: browsers are told to keep to HTTPS (D74). Sent only on HTTPS answers (behind a proxy, as told
// by X-Forwarded-Proto from a known proxy) and never to localhost.
if (!app.Environment.IsDevelopment())
    app.UseHsts();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "TalentBridge API v1");
        options.DocumentTitle = "TalentBridge API";
        options.EnablePersistAuthorization();
        options.DisplayRequestDuration();
    });
}

app.UseHttpsRedirection();

// Before authentication, so preflight requests are answered without a token; covers the REST API and the hub.
app.UseCors(CorsSetup.PolicyName);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHub<SupportHub>(SupportHub.Path);
app.MapTalentBridgeHealth();

app.Run();
return 0;
