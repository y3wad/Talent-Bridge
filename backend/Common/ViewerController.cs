using Microsoft.AspNetCore.Mvc;

namespace backend.Common;

/// <summary>Base for controllers that act for the signed-in user's profile (<see cref="Viewer"/>).</summary>
public abstract class ViewerController(ViewerResolver viewers) : ControllerBase
{
    /// <summary>Runs <paramref name="action"/> with the viewer, or answers 403 when the account has no profile.</summary>
    protected async Task<IActionResult> WithViewer(Func<Viewer, Task<IActionResult>> action, CancellationToken ct)
    {
        var viewer = await viewers.ResolveAsync(User, ct);
        return viewer is null ? Problem(statusCode: 403, title: "This account has no profile.") : await action(viewer);
    }
}
