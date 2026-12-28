namespace TalentBridge.Api;

// The backend's answers for registration and ID applications (backend/Universities, Organizations, Auth, Verification).

/// <summary>A university in the pick list. Partners show their email domain: their students register with it.</summary>
public sealed record UniversityOption(int Id, string Name, bool IsPartner, string? EmailDomain);

public sealed record CollegeOption(int Id, string Name, IReadOnlyList<MajorOption> Majors);

public sealed record MajorOption(int Id, string Name);

public sealed record RegisteredResponse(string Email);

public sealed record ApplicationReceivedResponse(int Id, string Email, string Status, DateTime SubmittedAt);
