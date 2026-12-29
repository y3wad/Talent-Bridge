namespace TalentBridge.Api;

// The backend's answers for registration and ID applications (backend/Universities, Organizations, Auth, Verification).

/// <summary>A university in the pick list. Partners show their email domain: their students register with it.</summary>
public sealed record UniversityOption(int Id, string Name, bool IsPartner, string? EmailDomain);

public sealed record CollegeOption(int Id, string Name, IReadOnlyList<MajorOption> Majors);

/// <summary>A major, with the category it is linked to: the challenges suggested to its students are chosen by it (D34).</summary>
public sealed record MajorOption(int Id, string Name, NamedOption? Category = null);

/// <summary>A code is on its way: the attempt it belongs to, until when it works, and when a new one can be asked for.</summary>
public sealed record EmailCodeResponse(Guid AttemptId, string Email, DateTime ExpiresAt, DateTime ResendAt);

/// <summary>The code was right: the proof that registration and the ID application ask for.</summary>
public sealed record EmailProofResponse(string EmailProof, string Email, DateTime ExpiresAt);

public sealed record RegisteredResponse(string Email);

public sealed record ApplicationReceivedResponse(int Id, string Email, string Status, DateTime SubmittedAt);
