using System.Globalization;

namespace TalentBridge.Api;

/// <summary>An address with its query, without the values that are missing.</summary>
public static class Query
{
    public static string Of(string path, Dictionary<string, object?> values)
    {
        var parts = values
            .Select(v => (v.Key, Text: Convert.ToString(v.Value, CultureInfo.InvariantCulture)))
            .Where(v => !string.IsNullOrEmpty(v.Text))
            .Select(v => $"{v.Key}={Uri.EscapeDataString(v.Text!)}")
            .ToList();
        return parts.Count == 0 ? path : $"{path}?{string.Join('&', parts)}";
    }
}
