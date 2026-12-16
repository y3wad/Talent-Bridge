namespace backend.Storage;

/// <summary>
/// Private file storage (D11). The database keeps only the returned key. The disk implementation can be replaced by
/// cloud object storage later (D27) without changes elsewhere.
/// </summary>
public interface IFileStorage
{
    /// <summary>Saves the content under a new random key ending in <paramref name="extension"/> (".jpg", ".png", ".webp").</summary>
    Task<string> SaveAsync(Stream content, string extension, CancellationToken ct);

    /// <summary>Opens a stored file, or null if it does not exist (or the key is not one this storage issues).</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct);

    /// <summary>Deletes a stored file. Deleting a file that is already gone is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken ct);
}

/// <summary>Settings from the "FileStorage" section.</summary>
public class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>
    /// Folder for private files, outside the web root. Empty means "App_Data/private" under the app's content root.
    /// </summary>
    public string? RootPath { get; set; }
}
