using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace backend.Pictures;

/// <summary>
/// The files of the profile pictures (D124), in a folder of their own, apart from the ID images. A picture has a random
/// name (32 hex characters) and one file for each size, so a name can never point outside the folder.
/// </summary>
public sealed partial class PictureFiles
{
    private readonly string _root;

    public PictureFiles(IOptions<PictureOptions> options, IWebHostEnvironment environment)
    {
        var configured = options.Value.RootPath;
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "pictures")
            : configured);
        Directory.CreateDirectory(_root);
    }

    /// <summary>Stores the images of a new picture and returns its name.</summary>
    public async Task<string> SaveAsync(IReadOnlyDictionary<PictureSize, byte[]> images, CancellationToken ct)
    {
        var name = RandomNumberGenerator.GetHexString(32, lowercase: true);
        try
        {
            foreach (var (size, image) in images)
                await File.WriteAllBytesAsync(PathOf(name, size), image, ct);
            return name;
        }
        catch
        {
            Delete(name);
            throw;
        }
    }

    /// <summary>Null when the file is gone.</summary>
    public async Task<byte[]?> ReadAsync(string name, PictureSize size, CancellationToken ct)
    {
        try
        {
            return IsName(name) ? await File.ReadAllBytesAsync(PathOf(name, size), ct) : null;
        }
        catch (FileNotFoundException)
        {
            return null; // replaced or removed a moment ago
        }
    }

    /// <summary>Deletes every size. Deleting a picture that is already gone is not an error.</summary>
    public void Delete(string name)
    {
        if (!IsName(name))
            return;
        foreach (var size in Enum.GetValues<PictureSize>())
            File.Delete(PathOf(name, size));
    }

    /// <summary>The names of the stored pictures whose files are all older than <paramref name="age"/>.</summary>
    public IReadOnlyList<string> NamesOlderThan(TimeSpan age)
    {
        var before = DateTime.UtcNow - age;
        return new DirectoryInfo(_root).EnumerateFiles("*.webp")
            .Where(f => f.Name.Length > 32 && IsName(f.Name[..32]))
            .GroupBy(f => f.Name[..32])
            .Where(g => g.All(f => f.LastWriteTimeUtc < before))
            .Select(g => g.Key).ToList();
    }

    private string PathOf(string name, PictureSize size) => Path.Combine(_root, $"{name}-{size.ToString().ToLowerInvariant()}.webp");

    private static bool IsName(string name) => NamePattern().IsMatch(name);

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex NamePattern();
}
