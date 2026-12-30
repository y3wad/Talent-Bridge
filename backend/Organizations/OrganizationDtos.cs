using System.ComponentModel.DataAnnotations;
using backend.Auth;
using backend.Models;
using backend.Pictures;
using backend.Support;

namespace backend.Organizations;

/// <summary>Admin: add a company or university. A partner must be a university with an email domain.</summary>
public record CreateOrganizationRequest(
    [Required, MaxLength(200)] string Name,
    OrganizationType Type,
    [MaxLength(100)] string? City,
    bool IsPartner,
    [MaxLength(253)] string? EmailDomain);

/// <summary>Admin: change an organization. Its type cannot change.</summary>
public record UpdateOrganizationRequest(
    [Required, MaxLength(200)] string Name,
    [MaxLength(100)] string? City,
    bool IsPartner,
    [MaxLength(253)] string? EmailDomain);

public record OrganizationSummaryResponse(
    int Id,
    string Name,
    OrganizationType Type,
    bool IsPartner,
    string? City,
    string? EmailDomain,
    int RepresentativeCount,
    int CollegeCount,
    DateTime CreatedAt);

/// <summary><see cref="IsLead"/> and <see cref="College"/> apply to university representatives only (D55).</summary>
public record RepresentativeResponse(int Id, string Email, string Name, bool IsLead, CollegeRef? College, bool IsActive) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}

public record CollegeSummaryResponse(int Id, string Name, int MajorCount, int RepresentativeCount, int StudentCount);

public record OrganizationDetailResponse(
    OrganizationSummaryResponse Organization,
    IReadOnlyList<RepresentativeResponse> Representatives,
    IReadOnlyList<CollegeSummaryResponse> Colleges,
    IReadOnlyList<EvaluatorResponse> Evaluators) : IShowsPhotos
{
    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf)
    {
        ShownPhotos.Set(Representatives, photoOf);
        ShownPhotos.Set(Evaluators, photoOf);
    }
}

/// <summary>An evaluator of the organization (D63); a university's evaluators belong to a college (D64).</summary>
public record EvaluatorResponse(int Id, string Email, string Name, CollegeRef? College, bool IsActive) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}

/// <summary>
/// Add an evaluator account to the organization (D63). <see cref="CollegeId"/> is required for a university's
/// evaluators (a college representative may leave it empty for their own college) and not allowed for a company's (D64).
/// </summary>
public record CreateEvaluatorRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(PasswordRules.MinLength), MaxLength(PasswordRules.MaxLength)] string Password,
    [Required, MaxLength(200)] string Name,
    [Range(1, int.MaxValue)] int? CollegeId = null);

/// <summary>Rename a representative (D107).</summary>
public record RenameRepresentativeRequest([Required, MaxLength(200)] string Name);

/// <summary>Rename an evaluator (D64).</summary>
public record RenameEvaluatorRequest([Required, MaxLength(200)] string Name);

/// <summary>
/// Add a representative account (D55). A company's representative uses neither <see cref="IsLead"/> nor
/// <see cref="CollegeId"/>. A university's is either its lead (Admins only; one per university) or in one college
/// (Admins or the university's lead).
/// </summary>
public record CreateRepresentativeRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(PasswordRules.MinLength), MaxLength(PasswordRules.MaxLength)] string Password,
    [Required, MaxLength(200)] string Name,
    bool IsLead = false,
    [Range(1, int.MaxValue)] int? CollegeId = null);

/// <summary>Move a university's (non-lead) representative to another college.</summary>
public record SetRepresentativeCollegeRequest([Range(1, int.MaxValue)] int CollegeId);

/// <summary>
/// Admin: make a representative of the university its lead. When it has a lead already, that lead either moves to
/// <see cref="FormerLeadCollegeId"/> or, with <see cref="RemoveFormerLead"/> (for example when they left the
/// university), loses the lead role and is disabled; their history is kept (D56).
/// </summary>
public record AppointLeadRequest(
    [Range(1, int.MaxValue)] int RepresentativeId,
    [Range(1, int.MaxValue)] int? FormerLeadCollegeId,
    bool RemoveFormerLead = false);

public record SetActiveRequest(bool IsActive);

public record CategoryRef(int Id, string Name);
public record MajorRef(int Id, string Name);

/// <summary><see cref="Category"/> is the challenge category recommendations use for this major, if linked.</summary>
public record MajorResponse(int Id, string Name, CategoryRef? Category);

public record CollegeResponse(int Id, string Name, IReadOnlyList<MajorResponse> Majors);

public record CollegeNameRequest([Required, MaxLength(College.MaxNameLength)] string Name);

public record MajorRequest(
    [Required, MaxLength(Major.MaxNameLength)] string Name,
    [Range(1, int.MaxValue)] int? CategoryId);

/// <summary>Student: pick a major from their university's list; it places them in its college.</summary>
public record SetMajorRequest([Range(1, int.MaxValue)] int MajorId);

public record StudentMajorResponse(MajorRef Major, CollegeRef College);

/// <summary>One student in a representative's read-only list (D22, D55), with their activity.</summary>
public record UniversityStudentResponse(
    string Email,
    string FullName,
    MajorRef? Major,
    CollegeRef? College,
    bool IsActive,
    int TeamCount,
    int SubmissionCount,
    int RewardCount,
    int JobOfferCount) : IShowsPhotos
{
    /// <summary>A short-lived address of the photo for <c>GET /api/pictures/{ticket}</c> (D124), or null.</summary>
    public string? Photo { get; set; }

    void IShowsPhotos.SetPhotos(Func<string, string?> photoOf) => Photo = photoOf(Email);
}
