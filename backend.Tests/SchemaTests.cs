using backend.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests;

/// <summary>What the migrations write by hand, because EF Core has no setting for it.</summary>
public class SchemaTests(ApiFactory api) : ApiTest(api)
{
    /// <summary>An email address is the key of an account, so whatever points to it must follow a changed address (DATABASE_V2.md).</summary>
    [Fact]
    public async Task Every_key_to_an_email_address_follows_a_change()
    {
        await using var db = Api.CreateDb();
        var keys = await db.Database.SqlQuery<string>($"""
            SELECT conname || ' ' || pg_get_constraintdef(oid) AS "Value" FROM pg_constraint
            WHERE contype = 'f' AND confrelid IN ('"Accounts"'::regclass, '"Students"'::regclass)
            """).ToListAsync();

        Assert.True(keys.Count >= 25, $"Only {keys.Count} keys were found.");
        Assert.All(keys, key => Assert.Contains("ON UPDATE CASCADE", key));
        // What only the account itself is about is deleted with it
        Assert.All(["RefreshTokens", "TwoFactorRecoveryCodes", "TwoFactorResets", "Notifications", "AccountPictures"], table =>
            Assert.EndsWith("ON UPDATE CASCADE ON DELETE CASCADE", Assert.Single(keys, key => key.StartsWith($"FK_{table}_Accounts_"))));
    }
}
