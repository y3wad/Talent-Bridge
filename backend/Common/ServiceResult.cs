using Microsoft.AspNetCore.Mvc;

namespace backend.Common;

public enum ServiceError { None, Validation, NotFound, Forbidden, Conflict, TooManyRequests }

/// <summary>Outcome of a service call: a value, or an error kind with a message for the client.</summary>
public record ServiceResult<T>(T? Value, ServiceError Error = ServiceError.None, string? Message = null)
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
            _ => StatusCodes.Status500InternalServerError
        };
        return controller.Problem(statusCode: status, title: result.Message);
    }
}
