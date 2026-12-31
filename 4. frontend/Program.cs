using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Components;
using TalentBridge.Services;
using TalentBridge.Startup;

var builder = WebApplication.CreateBuilder(args);

// Blazor pages, made interactive with a live server connection (D88)
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    // A picture comes over this connection in pieces of at most this size, and the browser waits for replies in between.
    // With the default of 32 KB a 4 MB picture takes half as long again on a slow connection (D98).
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 64 * 1024);

// ---- The backend API (D88): this server calls it for each user ----
var apiBaseUrl = FrontendStartup.RequireApiBaseUrl(builder.Configuration);
builder.Services.Configure<ApiOptions>(builder.Configuration.GetSection(ApiOptions.SectionName));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient<ApiClient>((services, http) =>
{
    http.BaseAddress = apiBaseUrl;
    http.Timeout = Timeout.InfiniteTimeSpan; // the client limits each call itself (Api:TimeoutSeconds, Api:UploadTimeoutSeconds)
});

// ---- Sign-in state, one per browser tab's connection (D90) ----
builder.Services.AddScoped<ClientAddress>();
builder.Services.AddScoped<BrowserKey>();
builder.Services.AddScoped<ISessionStore, BrowserSessionStore>();
builder.Services.AddScoped<AuthSession>();
builder.Services.AddScoped<SignInService>();
builder.Services.AddScoped(typeof(ITabStore<>), typeof(BrowserTabStore<>)); // what waits for an email code (D100, D103)
// ... and one list for the whole server, by which duplicated tabs share a sign-in without "Remember me" (D97), and which
// ends it when they are closed (D109)
builder.Services.AddTabSessionsFromConfiguration(builder.Configuration);

// ---- Data Protection keys (D90): they encrypt the stored sessions and protect the interactive connections.
// Outside Development they must be in a persistent folder that is backed up, or a restart signs everyone out.
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!builder.Environment.IsDevelopment())
    FrontendStartup.RequireWritableFolder(keysPath, "DataProtection:KeysPath",
        "for the frontend's Data Protection keys, on a persistent volume and in the backups");
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("TalentBridge.Frontend");
if (!string.IsNullOrWhiteSpace(keysPath))
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(Path.GetFullPath(keysPath)));

// ---- The reverse proxy in front of this server (D71, D88) ----
builder.Services.AddForwardedHeadersFromConfiguration(builder.Configuration);
builder.Services.AddHstsFromConfiguration(builder.Configuration);
builder.Services.AddHealthChecks();

builder.Services.AddContactFromConfiguration(builder.Configuration); // for the privacy policy and the terms (D126)
builder.Services.AddScoped<LanguageState>();      // Arabic / English (D95)
builder.Services.AddScoped<VisitorClock>();       // the browser's time zone (D101)
builder.Services.AddScoped<ISupportLive, SupportLive>(); // news about support conversations as they happen (D120)

builder.Services.AddScoped<Photos>();              // people's pictures (D124)
builder.Services.AddScoped<OwnPictures>();
builder.Services.AddScoped<UnreadNotifications>(); // the number on the bell (D104)
builder.Services.AddScoped<UniversityCounts>();   // university: the numbers in the sidebar (D117)
builder.Services.AddScoped<AdminCounts>();        // admin: the numbers in the sidebar (D113, D116)

var app = builder.Build();

app.UseForwardedHeaders();
app.UseSecurityHeaders(); // D125

if (!app.Environment.IsDevelopment())
{
    // Written without the pages and their connection, which may be what has failed (D121).
    app.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = ErrorDocument.WriteAsync, CreateScopeForErrors = true });
    app.UseHsts();
}
app.UseOneHostName(); // www goes to the site's own name (D133)
// An address that does not exist shows the site's own page, still with the status 404. Only when a browser opens it as a page:
// a missing picture or script gets no page (D121). Not with UseWhen: a branch has no routes of its own, so the answer would be empty.
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.Use((context, next) =>
{
    if (!HttpMethods.IsGet(context.Request.Method) || !context.Request.Headers.Accept.ToString().Contains("text/html"))
        context.Features.Get<IStatusCodePagesFeature>()!.Enabled = false;
    return next(context);
});

app.UseHttpsRedirection();
// Files in wwwroot (css, images, icons.svg, js/app.js). Their addresses stay the same with every release, so the browser
// asks each time whether its copy is still the newest: a new page must not meet an old js/app.js (D98).
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache" });
app.UseAntiforgery();

// For the container's health check: this server is up. The API's own /health tells about the database and the AI (D77).
app.MapHealthChecks("/health");

// A page that closes says so (D109). It has no form, so there is no antiforgery token: the page's own random key counts.
app.MapPost(ClosedTabs.Path, ClosedTabs.ReceiveAsync).DisableAntiforgery();

app.MapRazorComponents<App>()
    // Blazor's own rule about frames is left out: SecurityHeaders has a stricter one.
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null);

app.Run();

/// <summary>Visible to the tests.</summary>
public partial class Program;
