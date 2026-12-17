using TalentBridge.Components;
using TalentBridge.Services;

var builder = WebApplication.CreateBuilder(args);

// Blazor pages, made interactive with a live server connection
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Shared state for one visitor (one "scope" = one browser tab session)
builder.Services.AddScoped<LanguageState>();      // Arabic / English
builder.Services.AddScoped<NotificationState>();         // student: which notifications are read
builder.Services.AddScoped<CompanyNotificationState>();  // company: which notifications are read
builder.Services.AddScoped<UniversityRequestsState>();   // university: challenge requests from companies
builder.Services.AddScoped<UniversityNotificationState>(); // university: which notifications are read
builder.Services.AddScoped<AdminState>();                 // admin: account requests + challenges to review

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();      // files in wwwroot (css, images, icons.svg, js/app.js)
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
