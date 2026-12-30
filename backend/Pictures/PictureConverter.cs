using backend.Models;
using backend.Verification;
using SkiaSharp;

namespace backend.Pictures;

/// <summary>
/// Makes the images that are stored from an uploaded picture (D124): fixed sizes, cropped around the middle, in WebP.
/// Every pixel is drawn anew, so nothing else of the upload survives: no location, camera, comment or hidden data.
/// The size is read from the start of the file and checked before anything is decoded.
/// </summary>
public static class PictureConverter
{
    public const string ContentType = "image/webp";

    public const string NotAPicture = "The picture must be a JPEG, PNG or WebP image.";
    public const string TooSmall = "The picture is too small. Each side must have at least 96 pixels.";
    public const string TooManyPixels = "The picture has too many pixels. At most 10000 on each side and 40 million in all.";
    public const string Unreadable = "The picture cannot be read. It may be damaged. Choose another one.";

    // A PNG of 40 megapixels needs 160 MB while it is converted, so there is only ever one.
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    public static (int Width, int Height) Dimensions(PictureKind kind, PictureSize size) => (kind, size) switch
    {
        (PictureKind.Photo, PictureSize.Small) => (96, 96),
        (PictureKind.Photo, _) => (320, 320),
        (_, PictureSize.Small) => (480, 120),
        _ => (1600, 400)
    };

    /// <summary>The image of each size, or why the upload is refused.</summary>
    public static async Task<(IReadOnlyDictionary<PictureSize, byte[]>? Images, string? Problem)> ConvertAsync(byte[] upload, PictureKind kind, CancellationToken ct)
    {
        // By content, not by the file name or the declared type; the library knows more formats than the three.
        if (ProofImage.Detect(upload) is null)
            return (null, NotAPicture);
        await OneAtATime.WaitAsync(ct);
        try
        {
            return await Task.Run(() => Convert(upload, kind), ct);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    private static (IReadOnlyDictionary<PictureSize, byte[]>?, string?) Convert(byte[] upload, PictureKind kind)
    {
        using var data = SKData.CreateCopy(upload);
        using var codec = SKCodec.Create(data);
        if (codec is null)
            return (null, Unreadable);
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            return (null, NotAPicture);
        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width > PictureLimits.MaxSide || height > PictureLimits.MaxSide || (long)width * height > PictureLimits.MaxPixels)
            return (null, TooManyPixels);
        if (width < PictureLimits.MinSide || height < PictureLimits.MinSide)
            return (null, TooSmall);

        // Some formats can be decoded smaller, which takes less memory. The result still covers the largest image.
        var turned = codec.EncodedOrigin >= SKEncodedOrigin.LeftTop;
        var (needWidth, needHeight) = Dimensions(kind, PictureSize.Large);
        var need = Math.Max((float)needWidth / (turned ? height : width), (float)needHeight / (turned ? width : height));
        var decoded = need < 1 ? codec.GetScaledDimensions(need) : new SKSizeI(width, height);
        if (decoded.Width < width * need || decoded.Height < height * need)
            decoded = new SKSizeI(width, height);
        using var bitmap = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb()));
        if (bitmap.GetPixels() == IntPtr.Zero || codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            return (null, Unreadable);
        bitmap.SetImmutable();
        using var image = SKImage.FromBitmap(bitmap);
        return (Enum.GetValues<PictureSize>().ToDictionary(size => size, size => Draw(image, codec.EncodedOrigin, Dimensions(kind, size))), null);
    }

    private static byte[] Draw(SKImage image, SKEncodedOrigin origin, (int Width, int Height) target)
    {
        // Without a color space, so that no color profile is written either; the pixels are sRGB, which is what browsers expect then.
        using var surface = SKSurface.Create(new SKImageInfo(target.Width, target.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White); // behind transparent parts
        var (width, height) = origin >= SKEncodedOrigin.LeftTop ? (image.Height, image.Width) : (image.Width, image.Height);
        var scale = Math.Max((float)target.Width / width, (float)target.Height / height);
        canvas.Translate(target.Width / 2f, target.Height / 2f);
        canvas.Scale(scale);
        canvas.Translate(-width / 2f, -height / 2f);
        canvas.Concat(Upright(origin, width, height));
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var drawn = surface.Snapshot();
        using var encoded = drawn.Encode(SKEncodedImageFormat.Webp, 82);
        return encoded.ToArray();
    }

    /// <summary>Cameras store the picture as the sensor saw it and note how it was held; this turns it upright.</summary>
    private static SKMatrix Upright(SKEncodedOrigin origin, float width, float height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
        _ => SKMatrix.Identity
    };
}
