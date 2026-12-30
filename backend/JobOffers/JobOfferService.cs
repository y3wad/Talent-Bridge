using System.Linq.Expressions;
using backend.Challenges;
using backend.Common;
using backend.Data;
using backend.Models;
using backend.Notifications;
using Microsoft.EntityFrameworkCore;

namespace backend.JobOffers;

/// <summary>
/// Job offers (flow 7, UC24, UC25, UC38). A company's representatives and evaluators send them, attached to a win or
/// on their own (D21); each recipient answers separately; the company's representatives and Admins withdraw them.
/// An offer attached to a win goes only to students recorded in that submission (D51).
/// </summary>
public class JobOfferService(AppDbContext db)
{
    public async Task<ServiceResult<JobOfferResponse>> SendAsync(Viewer sender, SendJobOfferRequest request, CancellationToken ct)
    {
        var company = await db.Organizations.Where(o => o.Id == sender.OrganizationId)
            .Select(o => new { o.Id, o.Type, o.Name }).FirstOrDefaultAsync(ct);
        if (!sender.IsPoster || company is null || company.Type != OrganizationType.Company)
            return Fail<JobOfferResponse>(ServiceError.Forbidden, "Only a company's representatives and evaluators send job offers.");

        var title = request.Title.Trim();
        if (title.Length == 0)
            return Fail<JobOfferResponse>(ServiceError.Validation, "A job offer needs a position title.");
        if (request.RecipientEmails.Any(string.IsNullOrWhiteSpace))
            return Fail<JobOfferResponse>(ServiceError.Validation, "Recipient emails cannot be blank.");
        var emails = request.RecipientEmails.Select(EmailNormalizer.Normalize).Distinct().ToList();

        if ((request.SubmissionId is null) != (request.RewardId is null))
            return Fail<JobOfferResponse>(ServiceError.Validation,
                "To attach the offer to a win, give both the submission and the reward; to send it on its own, give neither.");
        if (request.RewardId is { } rewardId)
        {
            var reward = await db.Rewards.Where(r => r.Id == rewardId)
                .Select(r => new { r.SubmissionId, PostedBy = r.Submission.Challenge.PostedByOrganizationId })
                .FirstOrDefaultAsync(ct);
            if (reward is null || reward.SubmissionId != request.SubmissionId)
                return Fail<JobOfferResponse>(ServiceError.Validation, "The reward does not belong to that submission.");
            if (reward.PostedBy != company.Id)
                return Fail<JobOfferResponse>(ServiceError.Validation, "The win must be on one of your company's challenges.");
        }

        var found = await db.Students.Where(s => emails.Contains(s.Email) && s.Account.ArchivedAt == null).Select(s => s.Email).ToListAsync(ct);
        var missing = emails.Except(found).OrderBy(e => e).ToList();
        if (missing.Count > 0)
            return Fail<JobOfferResponse>(ServiceError.NotFound, $"No student with these emails: {string.Join(", ", missing)}.");

        if (request.SubmissionId is { } submissionId)
        {
            var members = await db.SubmissionMembers.Where(m => m.SubmissionId == submissionId)
                .Select(m => m.StudentEmail).ToListAsync(ct);
            var outside = emails.Except(members).OrderBy(e => e).ToList();
            if (outside.Count > 0)
                return Fail<JobOfferResponse>(ServiceError.Validation,
                    $"An offer attached to a win goes only to that team's members. Not in the team: {string.Join(", ", outside)}.");
        }

        var offer = new JobOffer
        {
            CompanyId = company.Id,
            SentByEmail = sender.Email,
            Title = title,
            SubmissionId = request.SubmissionId,
            RewardId = request.RewardId
        };
        foreach (var email in emails)
            offer.Recipients.Add(new JobOfferRecipient { StudentEmail = email });
        db.JobOffers.Add(offer);
        db.Notify(emails, NotificationKind.JobOffer, title, company.Name);
        await db.SaveChangesAsync(ct);
        return (await LoadAsync(offer.Id, ct))!;
    }

    /// <summary>Offers the viewer's company sent (representatives and evaluators of a company), or every offer for Admins.</summary>
    public async Task<IReadOnlyList<JobOfferResponse>> ListSentAsync(Viewer viewer, CancellationToken ct)
    {
        var offers = db.JobOffers.AsNoTracking();
        if (!viewer.IsAdmin)
            offers = offers.Where(j => j.CompanyId == viewer.OrganizationId);
        return await offers.OrderByDescending(j => j.SentAt).Select(Projection).ToListAsync(ct);
    }

    /// <summary>One offer, for its company's representatives and evaluators and Admins. Others get 404.</summary>
    public async Task<ServiceResult<JobOfferResponse>> GetAsync(Viewer viewer, int id, CancellationToken ct)
    {
        var offer = await db.JobOffers.AsNoTracking()
            .Where(j => j.Id == id && (viewer.IsAdmin || j.CompanyId == viewer.OrganizationId))
            .Select(Projection).FirstOrDefaultAsync(ct);
        return offer ?? Fail<JobOfferResponse>(ServiceError.NotFound, "Job offer not found.");
    }

    /// <summary>Offers the student received, each with only their own answer (D51).</summary>
    public async Task<IReadOnlyList<ReceivedJobOfferResponse>> ListReceivedAsync(Viewer student, CancellationToken ct) =>
        await db.JobOfferRecipients.AsNoTracking()
            .Where(r => r.StudentEmail == student.Email)
            .OrderByDescending(r => r.JobOffer.SentAt)
            .Select(ReceivedProjection)
            .ToListAsync(ct);

    /// <summary>The student accepts or declines; each recipient answers once.</summary>
    public async Task<ServiceResult<ReceivedJobOfferResponse>> RespondAsync(Viewer student, int id, bool accept, CancellationToken ct)
    {
        var recipient = await db.JobOfferRecipients.Include(r => r.JobOffer).Include(r => r.Student).FirstOrDefaultAsync(r => r.JobOfferId == id && r.StudentEmail == student.Email, ct);
        if (recipient is null)
            return Fail<ReceivedJobOfferResponse>(ServiceError.NotFound, "Job offer not found.");
        try
        {
            if (accept)
                recipient.Accept();
            else
                recipient.Decline();
        }
        catch (InvalidOperationException ex)
        {
            return Fail<ReceivedJobOfferResponse>(ServiceError.Conflict, ex.Message);
        }
        db.Notify(recipient.JobOffer.SentByEmail, accept ? NotificationKind.JobOfferAccepted : NotificationKind.JobOfferDeclined,
            recipient.JobOffer.Title, recipient.Student.FullName);
        await db.SaveChangesAsync(ct);
        return (await db.JobOfferRecipients.AsNoTracking()
            .Where(r => r.JobOfferId == id && r.StudentEmail == student.Email)
            .Select(ReceivedProjection).FirstAsync(ct));
    }

    /// <summary>
    /// The company's representatives and Admins withdraw an offer: every recipient who has not answered becomes
    /// Withdrawn. Evaluators cannot withdraw offers, even their own (D21).
    /// </summary>
    public async Task<ServiceResult<JobOfferResponse>> WithdrawAsync(Viewer viewer, int id, CancellationToken ct)
    {
        var offer = await db.JobOffers.Include(j => j.Recipients).FirstOrDefaultAsync(j => j.Id == id, ct);
        if (offer is null || !(viewer.IsAdmin || (viewer.IsPoster && viewer.OrganizationId == offer.CompanyId)))
            return Fail<JobOfferResponse>(ServiceError.NotFound, "Job offer not found.");
        if (!viewer.IsAdmin && viewer.Role != AccountRole.Representative)
            return Fail<JobOfferResponse>(ServiceError.Forbidden, "Only the company's representatives and Admins can withdraw an offer.");
        if (offer.Recipients.All(r => r.Status != JobOfferStatus.Pending))
            return Fail<JobOfferResponse>(ServiceError.Conflict, "Every recipient has already answered; there is nothing to withdraw.");

        var waiting = offer.Recipients.Where(r => r.Status == JobOfferStatus.Pending).Select(r => r.StudentEmail).ToList();
        offer.Withdraw();
        db.Notify(waiting, NotificationKind.JobOfferWithdrawn, offer.Title,
            await db.Organizations.Where(o => o.Id == offer.CompanyId).Select(o => o.Name).FirstAsync(ct));
        await db.SaveChangesAsync(ct);
        return (await LoadAsync(id, ct))!;
    }

    // ---------- Helpers ----------

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);

    private Task<JobOfferResponse?> LoadAsync(int id, CancellationToken ct) =>
        db.JobOffers.AsNoTracking().Where(j => j.Id == id).Select(Projection).FirstOrDefaultAsync(ct);

    private static readonly Expression<Func<JobOffer, JobOfferResponse>> Projection = j => new JobOfferResponse(
        j.Id,
        j.Title,
        new OrganizationRef(j.Company.Id, j.Company.Name),
        j.SentByEmail,
        j.SentAt,
        j.SubmissionId == null ? null
            : new JobOfferWinRef(j.SubmissionId.Value, j.RewardId!.Value, j.Submission!.Challenge.Id, j.Submission.Challenge.Title),
        j.Recipients.OrderBy(r => r.StudentEmail)
            .Select(r => new JobOfferRecipientResponse(r.StudentEmail, r.Student.FullName, r.Status, r.RespondedAt)).ToList());

    private static readonly Expression<Func<JobOfferRecipient, ReceivedJobOfferResponse>> ReceivedProjection = r => new ReceivedJobOfferResponse(
        r.JobOfferId,
        r.JobOffer.Title,
        new OrganizationRef(r.JobOffer.Company.Id, r.JobOffer.Company.Name),
        r.JobOffer.SentAt,
        r.JobOffer.SubmissionId == null ? null
            : new JobOfferWinRef(r.JobOffer.SubmissionId.Value, r.JobOffer.RewardId!.Value,
                r.JobOffer.Submission!.Challenge.Id, r.JobOffer.Submission.Challenge.Title),
        r.Status,
        r.RespondedAt);
}
