using TalentBridge.Auth;

namespace TalentBridge.Api;

// The backend's answers for organizations and their people (backend/Organizations/OrganizationDtos.cs) and for an
// Admin's changes to accounts (backend/Auth/StaffService.cs). A test compares them with the backend's.

public enum OrganizationType { Company, University }

public sealed record OrganizationSummaryResponse(
    int Id, string Name, OrganizationType Type, bool IsPartner, string? City, string? EmailDomain,
    int RepresentativeCount, int CollegeCount, DateTime CreatedAt)
{
    public bool IsUniversity => Type == OrganizationType.University;
}

/// <summary>Somebody who works for an organization, a representative or an evaluator, or for TalentBridge.</summary>
public interface IOrganizationPerson
{
    int Id { get; }
    string Email { get; }
    string Name { get; }
    CollegeRef? College { get; }
    bool IsActive { get; }
    /// <summary>For the Photo component.</summary>
    string? Photo { get; }
}

/// <summary>A university has one lead; its other representatives are in a college. A company's have neither (D55).</summary>
public sealed record RepresentativeResponse(int Id, string Email, string Name, bool IsLead, CollegeRef? College, bool IsActive, string? Photo = null) : IOrganizationPerson;

public sealed record EvaluatorResponse(int Id, string Email, string Name, CollegeRef? College, bool IsActive, string? Photo = null) : IOrganizationPerson;

public sealed record CollegeSummaryResponse(int Id, string Name, int MajorCount, int RepresentativeCount, int StudentCount);

public sealed record OrganizationDetailResponse(
    OrganizationSummaryResponse Organization,
    IReadOnlyList<RepresentativeResponse> Representatives,
    IReadOnlyList<CollegeSummaryResponse> Colleges,
    IReadOnlyList<EvaluatorResponse> Evaluators);

public sealed record AccountStatusResponse(string Email, string Role, bool IsActive, bool IsArchived = false);

/// <summary>What an Admin did, after which an account is in another list, or in none (D130).</summary>
public enum AccountStep { Archived, Restored, Deleted }

/// <summary>One of all accounts, for an Admin (D106). An Admin's belongs to no organization.</summary>
public sealed record AccountSummaryResponse(
    string Email, string Role, string Name, OrganizationRef? Organization,
    bool IsActive, bool TwoFactorEnabled, DateTime CreatedAt, DateTime? LastSignInAt, bool HasPictures = false, string? Photo = null, DateTime? ArchivedAt = null) : IOrganizationPerson
{
    int IOrganizationPerson.Id => 0; // changed by its email
    CollegeRef? IOrganizationPerson.College => null;
}

/// <summary>An Admin of TalentBridge (backend/Auth/StaffService.cs).</summary>
public sealed record StaffResponse(int Id, string Email, string Name, string JobTitle, bool IsActive, DateTime CreatedAt, string? Photo = null) : IOrganizationPerson
{
    CollegeRef? IOrganizationPerson.College => null;
}

/// <summary>What the text AI was missing and got again (backend/Ai/AiIndexSync.cs).</summary>
public sealed record AiIndexSyncReport(bool Available, int Checked, int Missing, int Indexed);
