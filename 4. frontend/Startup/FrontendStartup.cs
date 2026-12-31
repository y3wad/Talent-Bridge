using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.HttpOverrides;
using TalentBridge.Api;
using TalentBridge.Auth;
using TalentBridge.Services;

namespace TalentBridge.Startup;

/// <summary>
/// Startup settings and checks. Outside Development the app stops with a message naming the setting and its
/// environment variable when the API address or the Data Protection keys folder is missing (like the backend, D85).
/// </summary>
public static class FrontendStartup
{
    public const string ForwardedSection = "ForwardedHeaders";

    /// <summary>The API's address must be an absolute http or https URL.</summary>
    public static Uri RequireApiBaseUrl(IConfiguration configuration)
    {
        var value = configuration[$"{ApiOptions.SectionName}:{nameof(ApiOptions.BaseUrl)}"];
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
            throw new InvalidOperationException(
                "Api:BaseUrl is not set to the backend's address (for example http://127.0.0.1:8080). Set the Api__BaseUrl environment variable.");
        return new Uri(uri.ToString().TrimEnd('/') + "/");
    }

    /// <summary>Stops the startup unless the folder can be created and written to. The message names the setting, not the path.</summary>
    public static void RequireWritableFolder(string? path, string setting, string reason)
    {
        var variable = setting.Replace(":", "__");
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException(
                $"{setting} is not set. Outside Development it must name a private folder {reason}. Set the {variable} environment variable.");
        try
        {
            var folder = Directory.CreateDirectory(Path.GetFullPath(path));
            var probe = Path.Combine(folder.FullName, $".write-check-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, [1]);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new InvalidOperationException(
                $"{setting} is not a folder the app can write to ({ex.GetType().Name}). Set the {variable} environment variable to a private folder {reason} that the app's account can write to.");
        }
    }

    /// <summary>The address that the privacy policy and the terms name (D126). It may be missing, but not wrong.</summary>
    public static IServiceCollection AddContactFromConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        var email = configuration.GetSection(ContactOptions.SectionName).Get<ContactOptions>()?.Email?.Trim();
        if (!string.IsNullOrEmpty(email) && !MailAddress.TryCreate(email, out _))
            throw new InvalidOperationException(
                "Contact:Email is not an email address. Set the Contact__Email environment variable to the address people can write to, or leave it empty.");
        return services.Configure<ContactOptions>(options => options.Email = email);
    }

    /// <summary>The sign-ins without "Remember me" that this server keeps in memory (D97).</summary>
    public static IServiceCollection AddTabSessionsFromConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(TabSessionOptions.SectionName).Get<TabSessionOptions>() ?? new TabSessionOptions();
        if (options.MaxTabSessions < 1)
            throw new InvalidOperationException(
                "Sessions:MaxTabSessions must be 1 or more. Set the Sessions__MaxTabSessions environment variable.");
        if (options.EndAfterClosing < TimeSpan.FromSeconds(10))
            throw new InvalidOperationException(
                "Sessions:EndAfterClosing must be 10 seconds or more, or loading a page again signs people out. Set the Sessions__EndAfterClosing environment variable, for example 00:01:00.");
        if (options.EndWhenUnused < options.EndAfterClosing)
            throw new InvalidOperationException(
                "Sessions:EndWhenUnused must not be shorter than Sessions:EndAfterClosing. Set the Sessions__EndWhenUnused environment variable, for example 08:00:00.");
        return services
            .Configure<TabSessionOptions>(configuration.GetSection(TabSessionOptions.SectionName))
            .AddSingleton<TabSessions>()
            .AddHostedService<ClosedTabs>();
    }

    /// <summary>
    /// The reverse proxy in front of this server, as in the backend (D71): its X-Forwarded-For and X-Forwarded-Proto
    /// are believed only from <c>ForwardedHeaders:KnownProxies</c> (addresses) or <c>KnownNetworks</c> (CIDR ranges),
    /// so the user's address that this server forwards to the API (D88) cannot be chosen by the browser.
    /// </summary>
    public static IServiceCollection AddForwardedHeadersFromConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(ForwardedSection);
        var proxies = Entries(section, "KnownProxies").Select(entry => IPAddress.TryParse(entry, out var address)
            ? address
            : throw new InvalidOperationException($"{ForwardedSection}:KnownProxies entry \"{entry}\" is not an IP address.")).ToList();
        var networks = Entries(section, "KnownNetworks").Select(entry => entry.Contains('/') && System.Net.IPNetwork.TryParse(entry, out var network)
            ? network
            : throw new InvalidOperationException($"{ForwardedSection}:KnownNetworks entry \"{entry}\" is not an IP range. Use CIDR notation, for example 10.0.0.0/8.")).ToList();
        var forwardLimit = section.GetValue<int?>("ForwardLimit") ?? 1;
        if (forwardLimit < 1)
            throw new InvalidOperationException($"{ForwardedSection}:ForwardLimit must be 1 or more.");

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            // With both lists empty the framework would trust the headers from any sender, so nothing is applied then.
            options.ForwardedHeaders = proxies.Count + networks.Count == 0
                ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = forwardLimit;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
                options.KnownProxies.Add(proxy);
            foreach (var network in networks)
                options.KnownIPNetworks.Add(network);
        });
    }

    /// <summary>
    /// HSTS, sent outside Development over HTTPS: a year by default, and 7 days for a first deployment, as in the
    /// backend (D74).
    /// </summary>
    public static IServiceCollection AddHstsFromConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        var days = configuration.GetValue<int?>("Hsts:MaxAgeDays") ?? 365;
        if (days < 1)
            throw new InvalidOperationException("Hsts:MaxAgeDays must be 1 or more. Set the Hsts__MaxAgeDays environment variable.");
        return services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(days));
    }

    /// <summary>
    /// One address for the site (D133): with <c>Site:Host</c> set, a visitor who comes by another name in AllowedHosts,
    /// such as www, is sent to the same page there. Without it every name in AllowedHosts shows the site.
    /// </summary>
    public static WebApplication UseOneHostName(this WebApplication app)
    {
        var name = app.Configuration["Site:Host"]?.Trim();
        if (string.IsNullOrEmpty(name))
            return app;
        if (Uri.CheckHostName(name) == UriHostNameType.Unknown)
            throw new InvalidOperationException(
                "Site:Host is not a host name. Set the Site__Host environment variable to the site's name without the scheme or a port, for example talentbridge.example, or leave it empty.");

        var host = new HostString(name);
        app.Use((context, next) =>
        {
            var request = context.Request;
            if (string.Equals(request.Host.Host, name, StringComparison.OrdinalIgnoreCase))
                return next(context);
            var keepsMethod = !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method); // 308 instead of 301
            context.Response.Redirect(
                UriHelper.BuildAbsolute("https", host, request.PathBase, request.Path, request.QueryString), permanent: true, keepsMethod);
            return Task.CompletedTask;
        });
        return app;
    }

    private static IEnumerable<string> Entries(IConfigurationSection section, string key) =>
        (section.GetSection(key).Get<string[]>() ?? []).Select(e => e?.Trim() ?? string.Empty).Where(e => e.Length > 0);
}
