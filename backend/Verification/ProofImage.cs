using SkiaSharp;

namespace backend.Verification;

/// <summary>Recognises the accepted ID image formats by their first bytes (D53), not by the file name.</summary>
public static class ProofImage
{
    public record Format(string Extension, string ContentType);

    private static readonly Format Jpeg = new(".jpg", "image/jpeg");
    private static readonly Format Png = new(".png", "image/png");
    private static readonly Format WebP = new(".webp", "image/webp");

    /// <summary>The image format, or null when the bytes are not a JPEG, PNG or WebP image.</summary>
    public static Format? Detect(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return Jpeg;
        if (data.Length >= 8 && data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return Png;
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
            return WebP;
        return null;
    }

    /// <summary>
    /// Whether the image unpacks to more than 70 million pixels, read from its header without unpacking it. A file of a few
    /// kilobytes can claim gigabytes, which the ID verification service would then need as memory (D125). The largest pictures
    /// of common phones have 64 million.
    /// </summary>
    public static bool HasTooManyPixels(byte[] data)
    {
        using var copy = SKData.CreateCopy(data);
        using var codec = SKCodec.Create(copy);
        return codec is not null && (long)codec.Info.Width * codec.Info.Height > VerificationLimits.MaxProofPixels;
    }

    /// <summary>The content type for a stored key, from its extension.</summary>
    public static string ContentTypeOf(string key) => Path.GetExtension(key) switch
    {
        ".jpg" => Jpeg.ContentType,
        ".png" => Png.ContentType,
        ".webp" => WebP.ContentType,
        _ => "application/octet-stream"
    };
}
