using backend.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace backend.Common;

public static class DbErrors
{
    /// <summary>
    /// Saves changes. Returns false when a unique index refused them, for example when two requests race to create
    /// the same pending invitation or submission; the caller answers 409.
    /// </summary>
    public static async Task<bool> TrySaveAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
