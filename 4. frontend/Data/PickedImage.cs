using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace TalentBridge.Data;

/// <summary>
/// A picture that the API accepts, of a university ID (D53) or for a profile (D124): JPEG, PNG or WebP, at most 5 MB. The page
/// checks it before sending, so nobody waits for an upload that will be refused (D57). The API checks it again.
/// </summary>
public static class PickedImage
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

    /// <summary>
    /// The content of the chosen file, which comes from the browser in pieces; <paramref name="progress"/> gets the percent.
    /// Null when it cannot be read, for example because it was moved or changed since it was chosen.
    /// </summary>
    public static async Task<byte[]?> ReadAsync(IBrowserFile file, Action<int> progress)
    {
        try
        {
            using var bytes = new MemoryStream((int)file.Size);
            await using var stream = file.OpenReadStream(MaxBytes);
            var (piece, told) = (new byte[64 * 1024], 0);
            for (int read; (read = await stream.ReadAsync(piece)) > 0;)
            {
                bytes.Write(piece, 0, read);
                var percent = (int)(bytes.Length * 100 / file.Size);
                if (percent < told + 5)
                    continue;
                told = percent;
                progress(percent);
            }
            return bytes.ToArray();
        }
        catch (Exception ex) when (ex is IOException or JSException or TimeoutException or OperationCanceledException)
        {
            return null;
        }
    }
}
