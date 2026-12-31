namespace backend.Models;

// All enums are stored as text (member name exactly as written here).
// See AppDbContext.ConfigureConventions and DATABASE_V2.md "Enums".

public enum AccountRole
{
    Student,
    Representative,
    Evaluator,
    Admin
}

public enum OrganizationType
{
    Company,
    University
}

public enum VerificationMethod
{
    EmailDomain,
    StudentIdProof
}

public enum VerificationStatus
{
    Pending,
    Verified,
    Rejected
}

public enum ChallengeVisibility
{
    Public,
    University
}

public enum ChallengeDifficulty
{
    Beginner,
    Intermediate,
    Advanced
}

public enum ChallengeStatus
{
    Draft,
    PendingReview,
    Open,
    Blocked,
    Closed,
    Archived,
    /// <summary>A company's challenge for one university passed the check and waits for the university's answer (D135).</summary>
    PendingUniversity,
    /// <summary>The university declined (D135). The company can change it, go to another university or withdraw it.</summary>
    DeclinedByUniversity,
    /// <summary>The company gave it up before it opened (D135). Final, like <see cref="Closed"/>, but nobody else ever sees it.</summary>
    Withdrawn
}

/// <summary>A company's request to a university to run a challenge together (D135).</summary>
public enum CollaborationStatus
{
    Pending,
    Accepted,
    Declined,
    Cancelled,
    Ended
}

public enum MemberRole
{
    Leader,
    Member
}

public enum TeamInvitationStatus
{
    Pending,
    Accepted,
    Declined,
    Cancelled
}

/// <summary>A team's request to represent its university (D47).</summary>
public enum RepresentationStatus
{
    Pending,
    Approved,
    Declined
}

/// <summary>Where a challenge team stands (D46). Computed, not stored.</summary>
public enum TeamStage
{
    /// <summary>Not submitted yet and the challenge still takes submissions: members can change.</summary>
    Forming,
    /// <summary>Submitted, result not given yet: members are fixed.</summary>
    Submitted,
    /// <summary>The submission won, was not selected or was rejected: the team is closed.</summary>
    Finished,
    /// <summary>The challenge stopped taking submissions before the team submitted: the team is closed.</summary>
    Missed
}

/// <summary>
/// Submitted → UnderReview → Evaluated → Winner or NotSelected (valid, did not win); Rejected marks an invalid
/// submission and can happen at any point of the review (D19, D49).
/// </summary>
public enum SubmissionStatus
{
    Submitted,
    UnderReview,
    Evaluated,
    Winner,
    Rejected,
    NotSelected
}

public enum RewardType
{
    Cash,
    Internship,
    Certificate,
    Prize
}

public enum JobOfferStatus
{
    Pending,
    Accepted,
    Declined,
    Withdrawn
}

public enum SupportThreadStatus
{
    Open,
    Closed
}

/// <summary>A request to move a student to a major in another college (D56).</summary>
public enum MajorTransferStatus
{
    Pending,
    Accepted,
    Declined,
    Cancelled
}
