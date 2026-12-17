using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace backend.Ai;

/// <summary>
/// Calls the text AI service over HTTP: POST /classify, /quality, /recommend, /index/missing and /index with JSON bodies
/// (D38, D58).
/// </summary>
public class HttpAiService(HttpClient http, IOptions<AiOptions> options, ILogger<HttpAiService> logger) : IAiService
{
    private readonly bool _configured = !string.IsNullOrWhiteSpace(options.Value.BaseUrl);

    public Task<ClassifyResult?> ClassifyAsync(ChallengeText challenge, CancellationToken ct) =>
        PostAsync<ChallengeText, ClassifyResult>("classify", challenge, ct);

    public Task<QualityResult?> CheckQualityAsync(ChallengeText challenge, CancellationToken ct) =>
        PostAsync<ChallengeText, QualityResult>("quality", challenge, ct);

    public async Task<IReadOnlyList<Guid>?> RecommendAsync(RecommendRequest request, CancellationToken ct) =>
        (await PostAsync<RecommendRequest, RecommendResponse>("recommend", request, ct))?.ChallengeIds;

    public async Task<IReadOnlyList<Guid>?> FindMissingAsync(IReadOnlyList<Guid> challengeIds, CancellationToken ct) =>
        (await PostAsync<MissingRequest, MissingResponse>("index/missing", new MissingRequest(challengeIds), ct))?.Missing;

    public async Task<int?> IndexAsync(IReadOnlyList<ChallengeText> challenges, CancellationToken ct) =>
        (await PostAsync<IndexRequest, IndexResponse>("index", new IndexRequest(challenges), ct))?.Indexed;

    private async Task<TResponse?> PostAsync<TRequest, TResponse>(string path, TRequest body, CancellationToken ct)
        where TResponse : class
    {
        if (!_configured)
            return null;
        try
        {
            using var response = await http.PostAsJsonAsync(path, body, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI service /{Path} answered {Status}.", path, (int)response.StatusCode);
                return null;
            }
            return await response.Content.ReadFromJsonAsync<TResponse>(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            if (ct.IsCancellationRequested)
                throw;
            logger.LogWarning(ex, "AI service /{Path} is unavailable.", path);
            return null;
        }
    }

    private record RecommendResponse(IReadOnlyList<Guid> ChallengeIds);
    private record MissingRequest(IReadOnlyList<Guid> ChallengeIds);
    private record MissingResponse(IReadOnlyList<Guid> Missing);
    private record IndexRequest(IReadOnlyList<ChallengeText> Challenges);
    private record IndexResponse(int Indexed);
}
