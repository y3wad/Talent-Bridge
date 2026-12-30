using TalentBridge.Api;
using TalentBridge.Services;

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

    /// <summary>The role as the pages name it, in the language of the page.</summary>
    public string RoleLabel(LanguageState l) => Role switch
    {
        Roles.Student => l.T("طالب", "Student"),
        Roles.Representative when AtUniversity && IsLead => l.T("ممثل الجامعة الرئيسي", "Lead university representative"),
        Roles.Representative when AtUniversity => l.T("ممثل كلية", "College representative"),
        Roles.Representative => l.T("ممثل شركة", "Company representative"),
        Roles.Evaluator => l.T("مقيّم", "Evaluator"),
        Roles.Admin => l.T("مسؤول المنصة", "Platform admin"),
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
