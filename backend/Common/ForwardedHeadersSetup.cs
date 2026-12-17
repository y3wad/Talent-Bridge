using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace backend.Common;

/// <summary>
/// Reading the client's address and scheme from a reverse proxy (D71). X-Forwarded-For and X-Forwarded-Proto are
/// applied only when the request comes straight from a proxy listed in <c>ForwardedHeaders:KnownProxies</c>
/// (addresses) or <c>ForwardedHeaders:KnownNetworks</c> (CIDR ranges); from anyone else they are ignored. The
/// framework's default trust in loopback is removed, so with nothing configured the headers are never used. Only
/// the last <c>ForwardedHeaders:ForwardLimit</c> hops are read (default 1), so addresses a client writes into the
/// header itself are not believed. The rate limits then count the real client address.
/// </summary>
public static class ForwardedHeadersSetup
{
    public const string SectionName = "ForwardedHeaders";

    public static IServiceCollection AddTalentBridgeForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var proxies = new List<IPAddress>();
        foreach (var entry in Entries(section, "KnownProxies"))
            proxies.Add(IPAddress.TryParse(entry, out var address)
                ? address
                : throw new InvalidOperationException($"{SectionName}:KnownProxies entry \"{entry}\" is not an IP address."));

        var networks = new List<IPNetwork>();
        foreach (var entry in Entries(section, "KnownNetworks"))
            networks.Add(entry.Contains('/') && IPNetwork.TryParse(entry, out var network)
                ? network
                : throw new InvalidOperationException(
                    $"{SectionName}:KnownNetworks entry \"{entry}\" is not an IP range. Use CIDR notation, for example 10.0.0.0/8."));

        var forwardLimit = section.GetValue<int?>("ForwardLimit") ?? 1;
        if (forwardLimit < 1)
            throw new InvalidOperationException($"{SectionName}:ForwardLimit must be 1 or more.");

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            // With both lists empty the framework would trust the headers from any sender, so nothing is applied then.
            options.ForwardedHeaders = proxies.Count + networks.Count == 0
                ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = forwardLimit;
            options.KnownProxies.Clear();     // no default trust in loopback
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
                options.KnownProxies.Add(proxy);
            foreach (var network in networks)
                options.KnownIPNetworks.Add(network);
        });
    }

    private static IEnumerable<string> Entries(IConfigurationSection section, string key) =>
        (section.GetSection(key).Get<string[]>() ?? []).Select(e => e?.Trim() ?? string.Empty).Where(e => e.Length > 0);
}
