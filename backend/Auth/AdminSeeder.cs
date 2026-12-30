using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Auth;

/// <summary>
/// Creates the first Admin at startup from configuration (Seed:AdminEmail, Seed:AdminPassword, Seed:AdminName,
/// optional Seed:AdminJobTitle), only when no Admin account exists. Keep the values in user secrets or
/// environment variables, never in the repo. Later Admins are added by an Admin (UC40).
/// </summary>
public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, ILogger logger, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (await db.Accounts.AnyAsync(a => a.Role == AccountRole.Admin, ct))
            return;

        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        var name = config["Seed:AdminName"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(name))
        {
            logger.LogWarning("No Admin account exists and Seed:AdminEmail, Seed:AdminPassword or Seed:AdminName is not set. No Admin was created.");
            return;
        }
        if (PasswordStandard.Broken(password, email, name) is { Count: > 0 } broken) // D129
            throw new InvalidOperationException($"Seed:AdminPassword does not meet the password standard. {NewPassword.Problem(broken[0])}");

        var normalized = EmailNormalizer.Normalize(email);
        if (await db.Accounts.AnyAsync(a => a.Email == normalized, ct))
            throw new InvalidOperationException("Seed:AdminEmail is already used by a non-Admin account.");

        var passwords = scope.ServiceProvider.GetRequiredService<PasswordService>();
        db.Accounts.Add(new Account { Email = normalized, PasswordHash = passwords.Hash(password), Role = AccountRole.Admin });
        db.Admins.Add(new Admin
        {
            Email = normalized,
            Name = name.Trim(),
            JobTitle = string.IsNullOrWhiteSpace(config["Seed:AdminJobTitle"]) ? "Administrator" : config["Seed:AdminJobTitle"]!.Trim()
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded the first Admin account.");
    }
}
