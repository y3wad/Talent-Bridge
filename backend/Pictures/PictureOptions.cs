using System.ComponentModel.DataAnnotations;
using backend.Models;

namespace backend.Pictures;

/// <summary>Settings of the profile pictures (D124), from the <c>Pictures</c> section.</summary>
public class PictureOptions
{
    public const string SectionName = "Pictures";

    /// <summary>
    /// Folder for the profile pictures, outside the web root and apart from the ID images (<c>FileStorage:RootPath</c>).
    /// Empty means "App_Data/pictures" under the app's content root.
    /// </summary>
    public string? RootPath { get; set; }

    /// <summary>Uploads an account may try in any hour, refused ones included.</summary>
    public int UploadsPerHour { get; set; } = 10;
}

public static class PictureLimits
{
    public const long MaxBytes = 5 * 1024 * 1024;
    /// <summary>The picture plus the form around it.</summary>
    public const long MaxRequestBytes = MaxBytes + 64 * 1024;
    public const int MinSide = 96;
    public const int MaxSide = 10_000;
    /// <summary>Width times height: 40 megapixels.</summary>
    public const int MaxPixels = 40_000_000;
}

/// <summary>Both sizes that the server makes of each picture.</summary>
public enum PictureSize
{
    /// <summary>A photo of 96 × 96 pixels, for lists; a background of 480 × 120.</summary>
    Small,
    /// <summary>A photo of 320 × 320 pixels, for the profile page; a background of 1600 × 400.</summary>
    Large
}

/// <summary>The form of an upload.</summary>
public class PictureUploadRequest
{
    /// <summary>A JPEG, PNG or WebP image of at most 5 MB.</summary>
    [Required] public IFormFile? Picture { get; set; }
}

/// <summary>
/// An account's pictures, for the owner and for Admins. Each is a short-lived address for <c>GET /api/pictures/{ticket}</c>
/// that works only for the account it was given to; null when there is no such picture.
/// </summary>
public record AccountPicturesResponse(string? Photo, string? Background);
