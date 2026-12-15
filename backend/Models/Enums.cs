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
    Archived
}

public enum MemberRole
{
    Leader,
    Member
}

public enum SubmissionStatus
{
    Submitted,
    UnderReview,
    Evaluated,
    Winner,
    Rejected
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
