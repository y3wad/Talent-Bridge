using Microsoft.AspNetCore.Mvc;

namespace backend.Common;

public enum ServiceError { None, Validation, NotFound, Forbidden, Conflict, TooManyRequests, Unavailable }

/// <summary>Outcome of a service call: a value, or an error kind with a message for the client, and for a limit when to come back.</summary>
public record ServiceResult<T>(T? Value, ServiceError Error = ServiceError.None, string? Message = null, TimeSpan? RetryAfter = null)
{
    public bool Succeeded => Error == ServiceError.None;

    public static ServiceResult<T> Ok(T value) => new(value);
    public static ServiceResult<T> Fail(ServiceError error, string message) => new(default, error, message);

    public static implicit operator ServiceResult<T>(T value) => Ok(value);
}

public static class ServiceResultExtensions
{
    /// <summary>Maps a failed result to a ProblemDetails response, or a successful one to <paramref name="onSuccess"/>.</summary>
    public static IActionResult ToActionResult<T>(this ControllerBase controller, ServiceResult<T> result, Func<T, IActionResult> onSuccess)
    {
        if (result.Succeeded)
            return onSuccess(result.Value!);

        var status = result.Error switch
        {
            ServiceError.Validation => StatusCodes.Status400BadRequest,
            ServiceError.NotFound => StatusCodes.Status404NotFound,
            ServiceError.Forbidden => StatusCodes.Status403Forbidden,
            ServiceError.Conflict => StatusCodes.Status409Conflict,
            ServiceError.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ServiceError.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };
        if (result.RetryAfter is { } wait)
            backend.Auth.RateLimitAnswers.SetRetryAfter(controller.Response, wait);
        return controller.Problem(statusCode: status, title: result.Message);
    }
}
