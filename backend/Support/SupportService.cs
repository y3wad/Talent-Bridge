using backend.Common;
using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace backend.Support;

/// <summary>
/// Support threads between representatives and TalentBridge staff (flow 11; D23, D54, D55). Messages are stored
/// first, then pushed through <see cref="SupportHub"/>.
/// - Every Admin reads and replies in every thread; assigning only shows who owns it. Admins close and reopen threads.
/// - Company threads: every representative of the company.
/// - University threads belong to a college (its representatives and the university's lead) or are university-wide
///   (the lead only). College representatives can make their college's threads university-wide; the lead and Admins
///   move threads to any of the university's colleges.
/// - A closed thread is read-only until an Admin reopens it.
/// </summary>
public class SupportService(
    AppDbContext db,
    IHubContext<SupportHub, ISupportClient> hub,
    SupportConnections connections,
    ViewerResolver viewers)
{
    public async Task<ServiceResult<ThreadDetailResponse>> OpenAsync(Viewer viewer, OpenThreadRequest request, CancellationToken ct)
    {
        var subject = request.Subject?.Trim() ?? string.Empty;
        var body = request.Body?.Trim() ?? string.Empty;
        if (subject.Length == 0 || body.Length == 0)
            return Fail<ThreadDetailResponse>(ServiceError.Validation, "A thread needs a subject and a first message.");

        Representative? representative;
        if (viewer.IsAdmin)
        {
            if (request.RepresentativeId is null)
                return Fail<ThreadDetailResponse>(ServiceError.Validation, "Choose the representative to talk to.");
            representative = await db.Representatives.Include(r => r.Organization)
                .FirstOrDefaultAsync(r => r.Id == request.RepresentativeId && r.Account.ArchivedAt == null, ct);
            if (representative is null)
                return Fail<ThreadDetailResponse>(ServiceError.NotFound, "Representative not found.");
        }
        else
        {
            representative = await db.Representatives.Include(r => r.Organization)
                .FirstOrDefaultAsync(r => r.Email == viewer.Email, ct);
            if (representative is null)
                return Fail<ThreadDetailResponse>(ServiceError.Forbidden, "Only representatives and Admins use support threads.");
            if (request.RepresentativeId is not null && request.RepresentativeId != representative.Id)
                return Fail<ThreadDetailResponse>(ServiceError.Forbidden, "Representatives open threads for themselves.");
        }

        var scope = await ScopeForOpeningAsync(representative, request, ct);
        if (!scope.Succeeded)
            return Fail<ThreadDetailResponse>(scope.Error, scope.Message!);

        var thread = new SupportThread
        {
            RepresentativeId = representative.Id,
            AssignedAdminId = viewer.IsAdmin ? viewer.AdminId : null,
            OpenedByEmail = viewer.Email,
            Subject = subject,
            ReportedStudentEmail = scope.Value!.ReportedStudentEmail,
            CollegeId = scope.Value.CollegeId
        };
        thread.Messages.Add(new SupportMessage { SenderEmail = viewer.Email, Body = body });
        db.SupportThreads.Add(thread);
        await db.SaveChangesAsync(ct);

        var summary = (await SummaryAsync(thread.Id, ct))!;
        await hub.Clients.Groups(SupportHub.AudienceGroups(summary)).ThreadOpened(summary);
        return new ThreadDetailResponse(summary, await MessagesAsync(thread.Id, ct));
    }

    /// <summary>Threads the viewer can see, most recent activity first.</summary>
    public async Task<IReadOnlyList<ThreadSummaryResponse>> ListAsync(Viewer viewer, SupportThreadStatus? status, CancellationToken ct)
    {
        var query = Visible(viewer);
        if (status is not null)
            query = query.Where(t => t.Status == status);
        // Sorted on the entity: EF Core cannot sort on a member of the projected record.
        var sorted = query
            .OrderByDescending(t => t.Messages.Max(m => (DateTime?)m.SentAt) ?? t.CreatedAt)
            .ThenByDescending(t => t.Id);
        return await Project(sorted).ToListAsync(ct);
    }

    public async Task<ServiceResult<ThreadDetailResponse>> GetAsync(Viewer viewer, int id, CancellationToken ct)
    {
        if (!await CanAccessAsync(viewer, id, ct))
            return Fail<ThreadDetailResponse>(ServiceError.NotFound, "Thread not found.");
        return new ThreadDetailResponse((await SummaryAsync(id, ct))!, await MessagesAsync(id, ct));
    }

    /// <summary>Stores a message, then pushes it to the thread's group and the thread's new state to everyone who sees it.</summary>
    public async Task<ServiceResult<MessageResponse>> AddMessageAsync(Viewer viewer, int id, string? body, CancellationToken ct)
    {
        var text = body?.Trim() ?? string.Empty;
        if (text.Length == 0)
            return Fail<MessageResponse>(ServiceError.Validation, "A message cannot be empty.");
        if (text.Length > SupportMessage.MaxBodyLength)
            return Fail<MessageResponse>(ServiceError.Validation, $"A message can be at most {SupportMessage.MaxBodyLength} characters.");

        var thread = await Visible(viewer).FirstOrDefaultAsync(t => t.Id == id, ct);
        if (thread is null)
            return Fail<MessageResponse>(ServiceError.NotFound, "Thread not found.");
        if (thread.Status == SupportThreadStatus.Closed)
            return Fail<MessageResponse>(ServiceError.Conflict, "This thread is closed. An Admin can reopen it.");

        var message = new SupportMessage { ThreadId = id, SenderEmail = viewer.Email, Body = text };
        db.SupportMessages.Add(message);
        await db.SaveChangesAsync(ct);

        var response = (await MessagesAsync(id, ct, message.Id)).Single();
        await hub.Clients.Group(SupportHub.ThreadGroup(id)).MessageAdded(response);
        await PushUpdateAsync(id, ct);
        return response;
    }

    public async Task<ServiceResult<ThreadSummaryResponse>> AssignAsync(Viewer admin, int id, int? adminId, CancellationToken ct)
    {
        if (admin.AdminId is not int selfId)
            return Fail<ThreadSummaryResponse>(ServiceError.Forbidden, "Only TalentBridge staff assign threads.");
        var thread = await db.SupportThreads.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (thread is null)
            return Fail<ThreadSummaryResponse>(ServiceError.NotFound, "Thread not found.");

        var targetId = adminId ?? selfId;
        if (!await db.Admins.AnyAsync(a => a.Id == targetId && a.Account.IsActive, ct))
            return Fail<ThreadSummaryResponse>(ServiceError.NotFound, "No active Admin with that id.");

        thread.AssignedAdminId = targetId;
        await db.SaveChangesAsync(ct);
        return await PushUpdateAsync(id, ct);
    }

    /// <summary>
    /// Moves a university thread to university-wide (no college) or to a college (D55). The college's
    /// representatives may only make their thread university-wide; the lead and Admins move it anywhere in the
    /// university. Connections that can no longer see the thread leave its group.
    /// </summary>
    public async Task<ServiceResult<ThreadSummaryResponse>> MoveAsync(Viewer viewer, int id, int? collegeId, CancellationToken ct)
    {
        var thread = await Visible(viewer).Include(t => t.Representative).ThenInclude(r => r.Organization)
            .FirstOrDefaultAsync(t => t.Id == id, ct);
        if (thread is null)
            return Fail<ThreadSummaryResponse>(ServiceError.NotFound, "Thread not found.");
        var university = thread.Representative.Organization;
        if (university.Type != OrganizationType.University)
            return Fail<ThreadSummaryResponse>(ServiceError.Validation, "Only a university's threads belong to colleges.");
        if (thread.CollegeId == collegeId)
            return Fail<ThreadSummaryResponse>(ServiceError.Conflict,
                collegeId is null ? "This thread is already university-wide." : "This thread is already in that college.");

        if (collegeId is not null)
        {
            if (!viewer.IsAdmin && !viewer.IsLead)
                return Fail<ThreadSummaryResponse>(ServiceError.Forbidden,
                    "Only the university's lead representative or an Admin moves a thread to a college.");
            if (!await db.Colleges.AnyAsync(c => c.Id == collegeId && c.UniversityId == university.Id, ct))
                return Fail<ThreadSummaryResponse>(ServiceError.NotFound, "College not found at this university.");
        }

        var before = (await SummaryAsync(id, ct))!;
        thread.CollegeId = collegeId;
        await db.SaveChangesAsync(ct);

        var after = (await SummaryAsync(id, ct))!;
        await PruneThreadGroupAsync(id, ct);
        await hub.Clients.Group(SupportHub.ThreadGroup(id)).ThreadUpdated(after);
        // Old and new inboxes both hear: one list drops the thread, the other gains it.
        var groups = SupportHub.AudienceGroups(before).Union(SupportHub.AudienceGroups(after)).ToList();
        await hub.Clients.Groups(groups).ThreadListChanged(after);
        return after;
    }

    public Task<ServiceResult<ThreadSummaryResponse>> CloseAsync(int id, CancellationToken ct) =>
        ChangeStatusAsync(id, close: true, ct);

    public Task<ServiceResult<ThreadSummaryResponse>> ReopenAsync(int id, CancellationToken ct) =>
        ChangeStatusAsync(id, close: false, ct);

    /// <summary>Whether the viewer can see the thread (same rules as the list).</summary>
    public Task<bool> CanAccessAsync(Viewer viewer, int id, CancellationToken ct) =>
        Visible(viewer).AnyAsync(t => t.Id == id, ct);

    /// <summary>
    /// After an account's access changed (moved to another college, made or replaced as lead, disabled; D55): moves
    /// its live connections to the right inbox groups, takes them out of threads they can no longer see, and tells
    /// them to reload. A disabled account leaves every group.
    /// </summary>
    public async Task RefreshAccessAsync(string email, CancellationToken ct)
    {
        var open = connections.Of(email);
        if (open.Count == 0)
            return;

        foreach (var connection in open)
        {
            var viewer = await ActiveViewerAsync(connection.Email, connection.Role, ct);
            var wanted = viewer is null ? [] : SupportHub.InboxGroups(viewer).ToHashSet();
            foreach (var group in connection.Groups)
            {
                var keep = SupportHub.IsThreadGroup(group)
                    ? viewer is not null && await CanAccessAsync(viewer, int.Parse(group["thread-".Length..]), ct)
                    : wanted.Contains(group);
                if (!keep)
                {
                    await hub.Groups.RemoveFromGroupAsync(connection.Id, group, ct);
                    connections.Left(connection.Id, group);
                }
            }
            foreach (var group in wanted.Except(connection.Groups))
            {
                await hub.Groups.AddToGroupAsync(connection.Id, group, ct);
                connections.Joined(connection.Id, group);
            }
        }
        await hub.Clients.Clients(open.Select(c => c.Id).ToList()).AccessChanged();
    }

    private async Task<ServiceResult<ThreadSummaryResponse>> ChangeStatusAsync(int id, bool close, CancellationToken ct)
    {
        var thread = await db.SupportThreads.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (thread is null)
            return Fail<ThreadSummaryResponse>(ServiceError.NotFound, "Thread not found.");
        if (close && thread.Status == SupportThreadStatus.Closed)
            return Fail<ThreadSummaryResponse>(ServiceError.Conflict, "This thread is already closed.");
        if (!close && thread.Status != SupportThreadStatus.Closed)
            return Fail<ThreadSummaryResponse>(ServiceError.Conflict, "This thread is not closed.");

        if (close) thread.Close(); else thread.Reopen();
        await db.SaveChangesAsync(ct);
        return await PushUpdateAsync(id, ct);
    }

    private record OpeningScope(int? CollegeId, string? ReportedStudentEmail);

    /// <summary>Where a new thread belongs, from the representative it is with and the request (D55).</summary>
    private async Task<ServiceResult<OpeningScope>> ScopeForOpeningAsync(
        Representative representative, OpenThreadRequest request, CancellationToken ct)
    {
        var reportsStudent = !string.IsNullOrWhiteSpace(request.ReportedStudentEmail);
        if (representative.Organization.Type != OrganizationType.University)
        {
            if (reportsStudent)
                return Fail<OpeningScope>(ServiceError.Validation, "Only a university's threads can report a student.");
            if (request.CollegeId is not null || request.UniversityWide)
                return Fail<OpeningScope>(ServiceError.Validation, "A company's threads have no college.");
            return new OpeningScope(null, null);
        }

        if (request.CollegeId is not null && request.UniversityWide)
            return Fail<OpeningScope>(ServiceError.Validation, "Choose a college or university-wide, not both.");
        if (!representative.IsLead && representative.CollegeId is null)
            return Fail<OpeningScope>(ServiceError.Forbidden,
                "This representative has no college yet. The university's lead representative places them in one.");

        if (reportsStudent)
        {
            string email;
            try { email = EmailNormalizer.Normalize(request.ReportedStudentEmail!); }
            catch (ArgumentException) { return Fail<OpeningScope>(ServiceError.Validation, "Enter a valid student email."); }

            // Only the university's own students, and for a college representative only their college's; any other
            // email answers the same 404, so no other student is revealed (D54, D55).
            var student = await db.Students.AsNoTracking()
                .Where(s => s.Email == email && s.OrganizationId == representative.OrganizationId && s.Account.ArchivedAt == null)
                .Select(s => new { CollegeId = s.Major == null ? (int?)null : s.Major.CollegeId })
                .FirstOrDefaultAsync(ct);
            if (student is null || (!representative.IsLead && student.CollegeId != representative.CollegeId))
                return Fail<OpeningScope>(ServiceError.NotFound,
                    representative.IsLead ? "No student of this university has that email." : "No student of this college has that email.");
            if ((request.CollegeId is not null && request.CollegeId != student.CollegeId) || (request.UniversityWide && student.CollegeId is not null))
                return Fail<OpeningScope>(ServiceError.Validation, "A thread about a student belongs to the student's college.");
            return new OpeningScope(student.CollegeId, email);
        }

        if (!representative.IsLead)
        {
            if (request.CollegeId is not null && request.CollegeId != representative.CollegeId)
                return Fail<OpeningScope>(ServiceError.Forbidden,
                    "A college representative opens threads for their own college or university-wide.");
            return new OpeningScope(request.UniversityWide ? null : representative.CollegeId, null);
        }

        if (request.CollegeId is int collegeId
            && !await db.Colleges.AnyAsync(c => c.Id == collegeId && c.UniversityId == representative.OrganizationId, ct))
            return Fail<OpeningScope>(ServiceError.NotFound, "College not found at this university.");
        return new OpeningScope(request.CollegeId, null);
    }

    /// <summary>Takes connections that can no longer see a thread out of its group.</summary>
    private async Task PruneThreadGroupAsync(int threadId, CancellationToken ct)
    {
        var group = SupportHub.ThreadGroup(threadId);
        foreach (var connection in connections.In(group))
        {
            var viewer = await ActiveViewerAsync(connection.Email, connection.Role, ct);
            if (viewer is not null && await CanAccessAsync(viewer, threadId, ct))
                continue;
            await hub.Groups.RemoveFromGroupAsync(connection.Id, group, ct);
            connections.Left(connection.Id, group);
        }
    }

    private async Task<Viewer?> ActiveViewerAsync(string email, AccountRole role, CancellationToken ct)
    {
        if (!await db.Accounts.AsNoTracking().AnyAsync(a => a.Email == email && a.IsActive, ct))
            return null;
        return await viewers.ResolveAsync(email, role, ct);
    }

    /// <summary>Pushes the thread's state to its open chat windows and to everyone who lists it.</summary>
    private async Task<ThreadSummaryResponse> PushUpdateAsync(int id, CancellationToken ct)
    {
        var summary = (await SummaryAsync(id, ct))!;
        await hub.Clients.Group(SupportHub.ThreadGroup(id)).ThreadUpdated(summary);
        await hub.Clients.Groups(SupportHub.AudienceGroups(summary)).ThreadListChanged(summary);
        return summary;
    }

    /// <summary>
    /// Admins see every thread. Company representatives see their company's. A university's lead sees all of the
    /// university's threads; its college representatives see their college's (D55).
    /// </summary>
    private IQueryable<SupportThread> Visible(Viewer viewer)
    {
        if (viewer.IsAdmin)
            return db.SupportThreads;
        if (viewer.Role != AccountRole.Representative || viewer.OrganizationId is not int orgId)
            return db.SupportThreads.Where(_ => false);

        var own = db.SupportThreads.Where(t => t.Representative.OrganizationId == orgId);
        if (viewer.OrganizationType == OrganizationType.Company || viewer.IsLead)
            return own;
        return viewer.CollegeId is int collegeId
            ? own.Where(t => t.CollegeId == collegeId)
            : db.SupportThreads.Where(_ => false);
    }

    private Task<ThreadSummaryResponse?> SummaryAsync(int id, CancellationToken ct) =>
        Project(db.SupportThreads.Where(t => t.Id == id)).FirstOrDefaultAsync(ct);

    private static IQueryable<ThreadSummaryResponse> Project(IQueryable<SupportThread> threads) =>
        threads.AsNoTracking().Select(t => new ThreadSummaryResponse(
            t.Id,
            t.Subject,
            t.Status,
            new OrganizationRef(t.Representative.Organization.Id, t.Representative.Organization.Name, t.Representative.Organization.Type),
            new RepresentativeRef(t.Representative.Id, t.Representative.Name, t.Representative.Email),
            t.College == null ? null : new CollegeRef(t.College.Id, t.College.Name),
            t.Representative.Organization.Type == OrganizationType.University && t.CollegeId == null,
            t.AssignedAdmin == null ? null : new StaffRef(t.AssignedAdmin.Id, t.AssignedAdmin.Name),
            t.OpenedByEmail,
            t.ReportedStudent == null ? null : new ReportedStudentRef(t.ReportedStudent.Email, t.ReportedStudent.FullName),
            t.CreatedAt,
            t.ClosedAt,
            t.Messages.Max(m => (DateTime?)m.SentAt) ?? t.CreatedAt,
            t.Messages.Count));

    private Task<List<MessageResponse>> MessagesAsync(int threadId, CancellationToken ct, int? onlyId = null) =>
        db.SupportMessages.AsNoTracking()
            .Where(m => m.ThreadId == threadId && (onlyId == null || m.Id == onlyId))
            .OrderBy(m => m.SentAt).ThenBy(m => m.Id)
            .Select(m => new MessageResponse(
                m.Id,
                m.ThreadId,
                m.SenderEmail,
                db.Admins.Where(a => a.Email == m.SenderEmail).Select(a => a.Name).FirstOrDefault()
                    ?? db.Representatives.Where(r => r.Email == m.SenderEmail).Select(r => r.Name).FirstOrDefault()
                    ?? m.SenderEmail,
                m.Sender.Role,
                m.Body,
                m.SentAt))
            .ToListAsync(ct);

    private static ServiceResult<T> Fail<T>(ServiceError error, string message) => ServiceResult<T>.Fail(error, message);
}
