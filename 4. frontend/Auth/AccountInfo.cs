using TalentBridge.Api;

namespace TalentBridge.Auth;

/// <summary>
/// The signed-in account and its scope. Representatives belong to a company or a university; at a university they
/// are its lead (the whole university) or a college representative (their college, D55).
/// </summary>
public sealed record AccountInfo(
    string Email,
    string Role,
    string? Name,
    int? OrganizationId,
    string? OrganizationName,
    string? OrganizationType,
    bool IsLead,
    int? CollegeId,
    string? CollegeName)
{
    public bool IsStudent => Role == Roles.Student;
    public bool IsRepresentative => Role == Roles.Representative;
    public bool IsEvaluator => Role == Roles.Evaluator;
    public bool IsAdmin => Role == Roles.Admin;
    public bool AtUniversity => OrganizationType == OrganizationTypes.University;
    public bool AtCompany => OrganizationType == OrganizationTypes.Company;

    /// <summary>The first page after sign-in, and where a page of another role sends the account.</summary>
    public string HomePath => Role switch
    {
        Roles.Student => "dashboard",
        Roles.Representative when AtUniversity => "university",
        Roles.Representative => "company",
        Roles.Evaluator => "evaluator",
        Roles.Admin => "admin",
        _ => "",
    };

    /// <summary>The role as the pages name it, in Arabic.</summary>
    public string RoleLabel => Role switch
    {
        Roles.Student => "طالب",
        Roles.Representative when AtUniversity && IsLead => "ممثل الجامعة الرئيسي",
        Roles.Representative when AtUniversity => "ممثل كلية",
        Roles.Representative => "ممثل شركة",
        Roles.Evaluator => "مقيّم",
        Roles.Admin => "مسؤول المنصة",
        _ => Role,
    };
}

public static class OrganizationTypes
{
    public const string Company = "Company";
    public const string University = "University";
}

// The parts of GET /api/organizations/{id} the scope needs (backend/Organizations/OrganizationDtos.cs).
public sealed record CollegeRef(int Id, string Name);
public sealed record OrganizationSummary(int Id, string Name, string Type, bool IsPartner, string? City, string? EmailDomain);
public sealed record RepresentativeSummary(int Id, string Email, string Name, bool IsLead, CollegeRef? College, bool IsActive);
public sealed record OrganizationDetail(OrganizationSummary Organization, IReadOnlyList<RepresentativeSummary> Representatives);
