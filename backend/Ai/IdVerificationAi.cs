using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace backend.Ai;

/// <summary>
/// Settings for the ID verification AI, a service separate from the text AI (<see cref="AiOptions"/>), from the
/// "IdVerificationAi" section (D53). With no <see cref="BaseUrl"/> it counts as unavailable: applications get no flag.
/// </summary>
public class IdVerificationAiOptions
{
    public const string SectionName = "IdVerificationAi";

    /// <summary>For example http://localhost:8100. Empty means not configured.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// The service reads the card's text on a CPU, which takes a few seconds per image (D59); the applicant waits for it.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// The ID verification AI (D9, D53): checks whether a student ID image may be AI-generated or edited. It only flags;
/// an Admin always decides. Returns null when the service is not configured, does not answer in time, or fails.
/// </summary>
public interface IIdVerificationAi
{
    Task<IdCheckResult?> CheckIdImageAsync(byte[] image, string contentType, string fileName, IdApplicant applicant, CancellationToken ct);
}

/// <summary>
/// What the applicant typed, sent with the image so the service can compare it with the card's text and barcodes
/// (D59). <see cref="UniversityName"/> is the listed university's name or the typed one.
/// </summary>
public record IdApplicant(string FullName, string? UniversityName);

/// <summary><see cref="Score"/> is from 0 to 1; higher means more likely generated or edited.</summary>
public record IdCheckResult(bool Suspicious, double Score, IReadOnlyList<string>? Reasons);

/// <summary>
/// Calls POST /verify-id on the ID verification AI with multipart form data: the image (field "image") and the
/// applicant's "fullName" and "universityName" (D59).
/// </summary>
public class HttpIdVerificationAi(HttpClient http, IOptions<IdVerificationAiOptions> options, ILogger<HttpIdVerificationAi> logger)
    : IIdVerificationAi
{
    private readonly bool _configured = !string.IsNullOrWhiteSpace(options.Value.BaseUrl);

    public async Task<IdCheckResult?> CheckIdImageAsync(
        byte[] image, string contentType, string fileName, IdApplicant applicant, CancellationToken ct)
    {
        if (!_configured)
            return null;
        try
        {
            using var file = new ByteArrayContent(image);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            using var form = new MultipartFormDataContent
            {
                { file, "image", fileName },
                { new StringContent(applicant.FullName), "fullName" },
            };
            if (!string.IsNullOrWhiteSpace(applicant.UniversityName))
                form.Add(new StringContent(applicant.UniversityName), "universityName");
            using var response = await http.PostAsync("verify-id", form, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("ID verification AI answered {Status}.", (int)response.StatusCode);
                return null;
            }
            return await response.Content.ReadFromJsonAsync<IdCheckResult>(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            if (ct.IsCancellationRequested)
                throw;
            logger.LogWarning(ex, "ID verification AI is unavailable.");
            return null;
        }
    }
}
