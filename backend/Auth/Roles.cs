using backend.Models;

namespace backend.Auth;

/// <summary>Role names used in access tokens and in [Authorize(Roles = ...)]. They match <see cref="AccountRole"/>.</summary>
public static class Roles
{
    public const string Student = nameof(AccountRole.Student);
    public const string Representative = nameof(AccountRole.Representative);
    public const string Evaluator = nameof(AccountRole.Evaluator);
    public const string Admin = nameof(AccountRole.Admin);
}
