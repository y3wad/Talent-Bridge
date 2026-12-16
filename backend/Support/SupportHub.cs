using backend.Auth;
using backend.Common;
using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace backend.Support;

/// <summary>Events pushed to support thread clients (flow 11).</summary>
public interface ISupportClient
{
    /// <summary>A new message in a thread the client joined.</summary>
    Task MessageAdded(MessageResponse message);

    /// <summary>A joined thread changed: new message, assigned, closed, reopened or moved.</summary>
    Task ThreadUpdated(ThreadSummaryResponse thread);

    /// <summary>A thread the client can see (or could see until it moved) changed; for inbox lists.</summary>
    Task ThreadListChanged(ThreadSummaryResponse thread);

    /// <summary>A new thread the client can see.</summary>
    Task ThreadOpened(ThreadSummaryResponse thread);

    /// <summary>
    /// The client's access changed (moved to another college, made or replaced as lead): reload the thread list and
    /// rejoin open threads. Threads the client can no longer see were left already (D55).
    /// </summary>
    Task AccessChanged();
}

/// <summary>
/// The real-time support hub at /hubs/support (D23, D54, D55). Representatives and Admins connect with their access
/// token (query string <c>access_token</c> for WebSockets). On connect each joins its inbox groups
/// (<see cref="InboxGroups"/>): Admins "admins", company representatives their company's group, a university's lead
/// its lead group, and a college representative their college's group. <see cref="JoinThread"/> adds the caller to a
/// thread's group for its messages. Each call re-checks that the account is still active, so a disabled account stops
/// at once (D30).
/// </summary>
[Authorize(Roles = Roles.Representative + "," + Roles.Admin)]
public class SupportHub(ViewerResolver viewers, SupportService support, SupportConnections connections, AppDbContext db)
    : Hub<ISupportClient>
{
    public const string Path = "/hubs/support";
    public const string AdminsGroup = "admins";
    public static string OrganizationGroup(int organizationId) => $"org-{organizationId}";
    public static string LeadGroup(int universityId) => $"lead-{universityId}";
    public static string CollegeGroup(int collegeId) => $"college-{collegeId}";
    public static string ThreadGroup(int threadId) => $"thread-{threadId}";
    public static bool IsThreadGroup(string group) => group.StartsWith("thread-", StringComparison.Ordinal);

    /// <summary>The inbox groups of a viewer: where they hear about threads they can see.</summary>
    public static IReadOnlyList<string> InboxGroups(Viewer viewer)
    {
        if (viewer.IsAdmin)
            return [AdminsGroup];
        if (viewer.Role != AccountRole.Representative || viewer.OrganizationId is not int orgId)
            return [];
        if (viewer.OrganizationType == OrganizationType.Company)
            return [OrganizationGroup(orgId)];
        if (viewer.IsLead)
            return [LeadGroup(orgId)];
        return viewer.CollegeId is int collegeId ? [CollegeGroup(collegeId)] : [];
    }

    /// <summary>The inbox groups that see a thread: Admins, plus the company, or the lead and the thread's college.</summary>
    public static IReadOnlyList<string> AudienceGroups(ThreadSummaryResponse thread)
    {
        if (thread.Organization.Type == OrganizationType.Company)
            return [AdminsGroup, OrganizationGroup(thread.Organization.Id)];
        return thread.College is null
            ? [AdminsGroup, LeadGroup(thread.Organization.Id)]
            : [AdminsGroup, LeadGroup(thread.Organization.Id), CollegeGroup(thread.College.Id)];
    }

    public override async Task OnConnectedAsync()
    {
        var viewer = await ActiveViewerAsync();
        connections.Add(Context.ConnectionId, viewer.Email, viewer.Role);
        foreach (var group in InboxGroups(viewer))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, group);
            connections.Joined(Context.ConnectionId, group);
        }
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    /// <summary>Starts receiving a thread's messages. Fails for a thread the caller cannot see.</summary>
    public async Task JoinThread(int threadId)
    {
        var viewer = await ActiveViewerAsync();
        if (!await support.CanAccessAsync(viewer, threadId, Context.ConnectionAborted))
            throw new HubException("Thread not found.");
        await Groups.AddToGroupAsync(Context.ConnectionId, ThreadGroup(threadId));
        connections.Joined(Context.ConnectionId, ThreadGroup(threadId));
    }

    public async Task LeaveThread(int threadId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ThreadGroup(threadId));
        connections.Left(Context.ConnectionId, ThreadGroup(threadId));
    }

    /// <summary>Stores and pushes a message (same rules as POST /api/support/threads/{id}/messages).</summary>
    public async Task<MessageResponse> SendMessage(int threadId, string body)
    {
        var viewer = await ActiveViewerAsync();
        var result = await support.AddMessageAsync(viewer, threadId, body, Context.ConnectionAborted);
        if (!result.Succeeded)
            throw new HubException(result.Message);
        return result.Value!;
    }

    private async Task<Viewer> ActiveViewerAsync()
    {
        var viewer = Context.User is null ? null : await viewers.ResolveAsync(Context.User, Context.ConnectionAborted);
        var active = viewer is not null && await db.Accounts.AsNoTracking()
            .AnyAsync(a => a.Email == viewer.Email && a.IsActive, Context.ConnectionAborted);
        if (!active)
        {
            Context.Abort();
            throw new HubException("This account is disabled or has no profile.");
        }
        return viewer!;
    }
}
