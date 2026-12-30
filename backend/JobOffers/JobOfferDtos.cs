using System.ComponentModel.DataAnnotations;
using backend.Challenges;
using backend.Models;
using backend.Pictures;

namespace backend.JobOffers;

/// <summary>
/// Send a job offer (flow 7, D21, D51). Attach it to a win with both <see cref="SubmissionId"/> and
/// <see cref="RewardId"/>, or leave both empty to send it on its own.
/// </summary>
public record SendJobOfferRequest(
    [Required, MaxLength(JobOfferLimits.MaxTitleLength)] string Title,
    [Required, MinLength(1), MaxLength(JobOfferLimits.MaxRecipients)] List<string> RecipientEmails,
    int? SubmissionId,
    int? RewardId);

/// <summary>A student's answer to an offer.</summary>
public record RespondJobOfferRequest([Required] bool? Accept);

public record JobOfferRecipientResponse(string Email, string FullName, JobOfferStatus Status, DateTime? RespondedAt) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}

/// <summary>The win an offer is attached to.</summary>
public record JobOfferWinRef(int SubmissionId, int RewardId, Guid ChallengeId, string ChallengeTitle);

/// <summary>An offer as its company and Admins see it, with every recipient's answer.</summary>
public record JobOfferResponse(
    int Id,
    string Title,
    OrganizationRef Company,
    string SentByEmail,
    DateTime SentAt,
    JobOfferWinRef? Win,
    IReadOnlyList<JobOfferRecipientResponse> Recipients) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => ShownPhotos.Set(Recipients, photoOf);
}

/// <summary>An offer as its recipient sees it: their own answer only, not the other recipients (D51).</summary>
public record ReceivedJobOfferResponse(
    int Id,
    string Title,
    OrganizationRef Company,
    DateTime SentAt,
    JobOfferWinRef? Win,
    JobOfferStatus Status,
    DateTime? RespondedAt);

public static class JobOfferLimits
{
    public const int MaxTitleLength = 200;
    public const int MaxRecipients = 50;
}
