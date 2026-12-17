using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace backend.Storage;

/// <summary>
/// Stores files in a private folder on the server's disk (D11). Keys are random (32 hex characters plus an image
/// extension), so a key can never point outside the folder.
/// </summary>
public partial class LocalFileStorage : IFileStorage
{
    private static readonly string[] Extensions = [".jpg", ".png", ".webp"];
    private readonly string _root;

    public LocalFileStorage(IOptions<FileStorageOptions> options, IWebHostEnvironment environment, ILogger<LocalFileStorage> logger)
    {
        var configured = options.Value.RootPath;
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "private")
            : configured);
        Directory.CreateDirectory(_root);
        // The folder itself is not logged (D73): paths of private files stay out of the logs.
        logger.LogInformation("Private file storage is ready.");
    }

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken ct)
    {
        if (!Extensions.Contains(extension))
            throw new ArgumentException($"Unsupported extension '{extension}'.", nameof(extension));

        var key = Guid.NewGuid().ToString("N") + extension;
        var path = Path.Combine(_root, key);
        await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await content.CopyToAsync(file, ct);
        return key;
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct)
    {
        if (!IsValidKey(key))
            return Task.FromResult<Stream?>(null);
        var path = Path.Combine(_root, key);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        if (IsValidKey(key))
            File.Delete(Path.Combine(_root, key));
        return Task.CompletedTask;
    }

    private static bool IsValidKey(string key) => KeyPattern().IsMatch(key);

    [GeneratedRegex(@"^[0-9a-f]{32}\.(jpg|png|webp)$")]
    private static partial Regex KeyPattern();
}
