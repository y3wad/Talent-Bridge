namespace TalentBridge.Data;

/// <summary>
/// The picture of a university ID that the API accepts (D53): JPEG, PNG or WebP, at most 5 MB. The page checks it
/// before sending, so a student does not wait for an upload that will be refused (D57). The API checks it again.
/// </summary>
public static class IdImage
{
    public const long MaxBytes = 5 * 1024 * 1024;

    /// <summary>For the file picker. On an iPhone it also turns a HEIC photo into a JPEG.</summary>
    public const string Accept = "image/jpeg,image/png,image/webp";

    public static bool IsAcceptedType(string contentType) => Accept.Split(',').Contains(contentType, StringComparer.OrdinalIgnoreCase);

    /// <summary>The type by the first bytes, because a name can be wrong. Null when it is none of the three.</summary>
    public static string? TypeOf(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
            return "image/jpeg";
        if (bytes.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return "image/png";
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8))
            return "image/webp";
        return null;
    }
}
