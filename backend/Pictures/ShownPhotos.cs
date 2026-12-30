using System.Security.Claims;
using backend.Auth;
using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace backend.Pictures;

/// <summary>
/// An answer that shows people (D124), or that holds such answers. It asks for the photo of each by email address and keeps
/// what it gets: a ticket, or null. A type that holds one of these must be one too (<c>PictureTests</c> checks it).
/// </summary>
public interface IShowsPhotos
{
    void SetPhotos(Func<string, string?> photoOf);
}

/// <summary>
/// Adds the photos to every answer that shows people. It is the only place that gives them out, always for the person
/// signed in, and never a student's photo to an evaluator, who scores students' work.
/// </summary>
public sealed class ShownPhotos(AppDbContext db, PictureTickets tickets) : IAsyncResultFilter
{
    /// <summary>For an answer that holds a list of others.</summary>
    public static void Set<T>(IEnumerable<T> answers, Func<string, string?> photoOf)
    {
        foreach (var answer in answers)
            (answer as IShowsPhotos)?.SetPhotos(photoOf);
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: { } value } && context.HttpContext.User.FindFirstValue(AuthClaims.Email) is { } viewer)
        {
            IReadOnlyList<IShowsPhotos> answers = value switch
            {
                IShowsPhotos one => [one],
                IEnumerable<IShowsPhotos> many => many.ToList(),
                _ => []
            };
            if (answers.Count > 0)
                await FillAsync(answers, viewer, context.HttpContext.User.IsInRole(Roles.Evaluator), context.HttpContext.RequestAborted);
        }
        await next();
    }

    private async Task FillAsync(IReadOnlyList<IShowsPhotos> answers, string viewer, bool withoutStudents, CancellationToken ct)
    {
        var shown = new HashSet<string>(StringComparer.Ordinal);
        foreach (var answer in answers)
            answer.SetPhotos(email => { shown.Add(email); return null; });
        if (shown.Count == 0)
            return;
        var photos = await db.AccountPictures.AsNoTracking()
            .Where(p => p.Kind == PictureKind.Photo && shown.Contains(p.AccountEmail) && (!withoutStudents || p.Account.Role != AccountRole.Student))
            .ToDictionaryAsync(p => p.AccountEmail, p => tickets.Create(viewer, p.Name), ct);
        if (photos.Count > 0)
            foreach (var answer in answers)
                answer.SetPhotos(photos.GetValueOrDefault);
    }
}
