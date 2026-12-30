namespace TalentBridge.Api;

// The backend's answers for job offers (backend/JobOffers/JobOfferDtos.cs).

public enum JobOfferStatus { Pending, Accepted, Declined, Withdrawn }

/// <summary>The win that an offer belongs to.</summary>
public sealed record JobOfferWinRef(int SubmissionId, int RewardId, Guid ChallengeId, string ChallengeTitle);

public sealed record JobOfferRecipientResponse(string Email, string FullName, JobOfferStatus Status, DateTime? RespondedAt, string? Photo = null);

/// <summary>An offer as its company and the Admins see it, with the answer of every student.</summary>
public sealed record JobOfferResponse(
    int Id, string Title, OrganizationRef Company, string SentByEmail, DateTime SentAt, JobOfferWinRef? Win, IReadOnlyList<JobOfferRecipientResponse> Recipients)
{
    public const string List = "api/job-offers";
    public const int MaxTitleLength = 200, MaxRecipients = 50; // JobOfferLimits in the backend

    /// <summary>Somebody has not answered yet, so the offer can still be withdrawn.</summary>
    public bool Waits => Recipients.Any(r => r.Status == JobOfferStatus.Pending);
}

/// <summary>An offer as the student sees it: only the own answer (D51).</summary>
public sealed record ReceivedJobOfferResponse(
    int Id, string Title, OrganizationRef Company, DateTime SentAt, JobOfferWinRef? Win, JobOfferStatus Status, DateTime? RespondedAt)
{
    public const string List = "api/job-offers/received";

    public bool Waits => Status == JobOfferStatus.Pending;
}
