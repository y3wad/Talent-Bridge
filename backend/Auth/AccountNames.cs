using backend.Data;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

public static class AccountNames
{
    /// <summary>The name in the profile of this account, whatever its role; null when there is no such account.</summary>
    public static Task<string?> NameOfAsync(this AppDbContext db, string email, CancellationToken ct) => db.Accounts
        .Where(a => a.Email == email)
        .Select(a => a.Student!.FullName ?? a.Representative!.Name ?? a.Evaluator!.Name ?? a.Admin!.Name)
        .FirstOrDefaultAsync(ct);
}
