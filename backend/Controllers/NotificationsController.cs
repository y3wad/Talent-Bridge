using backend.Auth;
using backend.Challenges;
using backend.Common;
using backend.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

/// <summary>Your own notifications (D104, UC61). Admins have none: what waits for them is on their home page (D105).</summary>
[ApiController]
[Route("api/notifications")]
[Authorize(Roles = Roles.Student + "," + Roles.Representative + "," + Roles.Evaluator)]
public class NotificationsController(NotificationService notifications, ViewerResolver viewers) : ViewerController(viewers)
{
    /// <summary>Your notifications, the newest first, at most 50 on a page; <c>unread=true</c> leaves the others out. They are deleted after 90 days.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<NotificationResponse>>(StatusCodes.Status200OK)]
    public Task<IActionResult> List(CancellationToken ct, [FromQuery] bool unread = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        WithViewer(async v => Ok(await notifications.ListAsync(v, unread, page, pageSize, ct)), ct);

    /// <summary>How many of your notifications are unread. The website asks once a minute.</summary>
    [HttpGet("unread")]
    [ProducesResponseType<UnreadNotificationsResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> Unread(CancellationToken ct) => WithViewer(async v => Ok(await notifications.UnreadAsync(v, ct)), ct);

    /// <summary>Mark one notification as read. Again is no error. Answers with what is still unread.</summary>
    [HttpPost("{id:long}/read")]
    [ProducesResponseType<UnreadNotificationsResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> Read(long id, CancellationToken ct) =>
        WithViewer(async v => this.ToActionResult(await notifications.MarkReadAsync(v, id, ct), Ok), ct);

    /// <summary>Mark every notification up to one as read: give the newest one that you show.</summary>
    [HttpPost("read")]
    [ProducesResponseType<UnreadNotificationsResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> ReadUpTo(ReadNotificationsRequest request, CancellationToken ct) =>
        WithViewer(async v => Ok(await notifications.MarkReadUpToAsync(v, request.UpToId, ct)), ct);
}
