using backend.Auth;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Pictures;

/// <summary>Limits the uploads of each account (D124). In memory and bounded, like the other limits (D82).</summary>
public sealed class PictureUploadLimiter(IOptions<PictureOptions> options, IOptions<AuthRateLimitOptions> limits, TimeProvider time)
{
    private readonly RateLimitCounterStore _uploads = new(TimeSpan.FromHours(1), limits.Value.MaxTrackedKeys, time);

    /// <summary>Counts one upload; or says how long to wait when the hour's number is used up.</summary>
    public TimeSpan? Take(string email)
    {
        var (count, wait) = _uploads.Peek(email);
        if (count >= Math.Max(1, options.Value.UploadsPerHour))
            return wait;
        _uploads.Increment(email);
        return null;
    }

    /// <summary>Starts the account's hour again (for tests).</summary>
    public void Forget(string email) => _uploads.Reset(email);
}

/// <summary>An account's photo and background (D124): upload, replace, remove and show.</summary>
public class PictureService(AppDbContext db, PictureFiles files, PictureTickets tickets, PictureUploadLimiter limiter, ILogger<PictureService> logger)
{
    /// <summary>The pictures of <paramref name="email"/>, as addresses for <paramref name="viewer"/>. The caller has checked that they may see them.</summary>
    public async Task<AccountPicturesResponse> GetAsync(string viewer, string email, CancellationToken ct)
    {
        var owner = EmailNormalizer.Normalize(email);
        var names = await db.AccountPictures.AsNoTracking().Where(p => p.AccountEmail == owner).ToDictionaryAsync(p => p.Kind, p => p.Name, ct);
        string? Ticket(PictureKind kind) => names.TryGetValue(kind, out var name) ? tickets.Create(viewer, name) : null;
        return new AccountPicturesResponse(Ticket(PictureKind.Photo), Ticket(PictureKind.Background));
    }

    public async Task<ServiceResult<AccountPicturesResponse>> UploadAsync(string email, PictureKind kind, IFormFile picture, CancellationToken ct)
    {
        if (limiter.Take(email) is { } wait)
            return new ServiceResult<AccountPicturesResponse>(null, ServiceError.TooManyRequests,
                "Too many pictures uploaded. " + RateLimitAnswers.TryAgainIn(wait), wait);
        if (picture.Length > PictureLimits.MaxBytes)
            return Refuse("The picture must be at most 5 MB. Make it smaller and upload it again.");

        using var buffer = new MemoryStream((int)picture.Length);
        await picture.CopyToAsync(buffer, ct);
        var (images, problem) = await PictureConverter.ConvertAsync(buffer.ToArray(), kind, ct);
        if (images is null)
            return Refuse(problem!);

        var name = await files.SaveAsync(images, ct);
        string? replaced;
        try
        {
            // The account's row is held, so of two uploads at the same time the later one replaces the earlier one.
            await using var held = await AccountLock.TakeAsync(db, email, ct);
            if (held is null)
                throw new InvalidOperationException("The account no longer exists."); // checked with the token a moment ago
            var row = await db.AccountPictures.SingleOrDefaultAsync(p => p.AccountEmail == email && p.Kind == kind, ct);
            replaced = row?.Name;
            if (row is null)
                db.AccountPictures.Add(row = new AccountPicture { AccountEmail = email, Kind = kind });
            (row.Name, row.UploadedAt) = (name, DateTime.UtcNow);
            await db.SaveChangesAsync(ct);
            await held.CommitAsync(ct);
        }
        catch
        {
            Delete(name);
            throw;
        }
        if (replaced is not null)
            Delete(replaced);
        return await GetAsync(email, email, ct);
    }

    /// <summary>Removes the own picture; fine when there is none.</summary>
    public async Task<AccountPicturesResponse> RemoveAsync(string email, PictureKind kind, CancellationToken ct)
    {
        await RemoveOneAsync(email, kind, byAdmin: false, ct);
        return await GetAsync(email, email, ct);
    }

    /// <summary>Admin: the pictures of any account.</summary>
    public async Task<ServiceResult<AccountPicturesResponse>> GetForAdminAsync(string admin, string email, CancellationToken ct)
    {
        var owner = EmailNormalizer.Normalize(email);
        return await db.Accounts.AnyAsync(a => a.Email == owner, ct)
            ? await GetAsync(admin, owner, ct)
            : ServiceResult<AccountPicturesResponse>.Fail(ServiceError.NotFound, "Account not found.");
    }

    /// <summary>Admin: removes a picture, and tells its owner.</summary>
    public async Task<ServiceResult<AccountPicturesResponse>> RemoveByAdminAsync(string admin, string email, PictureKind kind, CancellationToken ct)
    {
        var owner = EmailNormalizer.Normalize(email);
        if (!await db.Accounts.AnyAsync(a => a.Email == owner, ct))
            return ServiceResult<AccountPicturesResponse>.Fail(ServiceError.NotFound, "Account not found.");
        if (await RemoveOneAsync(owner, kind, byAdmin: true, ct))
            logger.LogInformation("An Admin removed a {Kind} picture.", kind);
        return await GetAsync(admin, owner, ct);
    }

    /// <summary>The image behind a ticket, for the account it was given to.</summary>
    public async Task<ServiceResult<byte[]>> ReadAsync(string viewer, string ticket, PictureSize size, CancellationToken ct) =>
        // The row counts, not the file: a removed picture is gone at once, even if its file could not be deleted yet.
        tickets.Read(viewer, ticket) is { } name && await db.AccountPictures.AnyAsync(p => p.Name == name, ct)
        && await files.ReadAsync(name, size, ct) is { } image
            ? image
            : ServiceResult<byte[]>.Fail(ServiceError.NotFound, "Picture not found.");

    /// <summary>Deletes files that no picture uses: left behind when a file could not be deleted, or by a restored backup.</summary>
    public async Task<int> DeleteUnusedFilesAsync(TimeSpan olderThan, CancellationToken ct)
    {
        var stored = files.NamesOlderThan(olderThan); // read before the rows, so that a new picture is not taken for an unused one
        var used = await db.AccountPictures.Select(p => p.Name).ToHashSetAsync(ct);
        var unused = stored.Where(name => !used.Contains(name)).ToList();
        foreach (var name in unused)
            files.Delete(name);
        return unused.Count;
    }

    private async Task<bool> RemoveOneAsync(string email, PictureKind kind, bool byAdmin, CancellationToken ct)
    {
        await using var held = await AccountLock.TakeAsync(db, email, ct);
        if (held is null || await db.AccountPictures.SingleOrDefaultAsync(p => p.AccountEmail == email && p.Kind == kind, ct) is not { } row)
            return false;
        db.AccountPictures.Remove(row);
        if (byAdmin && held.Account.Role != AccountRole.Admin) // Admins have no notifications
            db.Notify(email, kind == PictureKind.Photo ? NotificationKind.PhotoRemoved : NotificationKind.BackgroundRemoved, string.Empty);
        await db.SaveChangesAsync(ct);
        await held.CommitAsync(ct);
        Delete(row.Name);
        return true;
    }

    /// <summary>The picture is replaced or gone either way; a file that cannot be deleted now goes with the next clean-up.</summary>
    private void Delete(string name)
    {
        try
        {
            files.Delete(name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("The files of an old picture could not be deleted ({Error}); the next clean-up tries again.", ex.GetType().Name);
        }
    }

    private static ServiceResult<AccountPicturesResponse> Refuse(string problem) =>
        ServiceResult<AccountPicturesResponse>.Fail(ServiceError.Validation, problem);
}

/// <summary>Deletes unused picture files at startup and once a day (D124).</summary>
public sealed class PictureCleanup(IServiceScopeFactory scopes, ILogger<PictureCleanup> logger) : BackgroundService
{
    // An upload writes its files a moment before its row.
    private static readonly TimeSpan Settled = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var deleted = await scope.ServiceProvider.GetRequiredService<PictureService>().DeleteUnusedFilesAsync(Settled, stoppingToken);
                if (deleted > 0)
                    logger.LogInformation("Deleted the files of {Count} unused picture(s).", deleted);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "The clean-up of the pictures failed; it runs again tomorrow.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
