using Microsoft.AspNetCore.Mvc;

namespace backend.Common;

/// <summary>
/// Turns "the request body is over the endpoint's size limit" into a clear 413 the user can act on, instead of the
/// framework's raw form-reading error (D57). Other invalid requests keep the default answer.
/// </summary>
public static class TooLargeRequests
{
    public static void Configure(ApiBehaviorOptions options)
    {
        var fallback = options.InvalidModelStateResponseFactory;
        options.InvalidModelStateResponseFactory = context =>
        {
            if (!IsBodyTooLarge(context))
                return fallback(context);
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status413PayloadTooLarge,
                Title = "The upload is too large. An ID image must be at most 5 MB: make it smaller and upload it again.",
            };
            return new ObjectResult(problem) { StatusCode = StatusCodes.Status413PayloadTooLarge };
        };
    }

    private static bool IsBodyTooLarge(ActionContext context) =>
        context.ModelState.Values.SelectMany(v => v.Errors).Any(e =>
            IsTooLarge(e.Exception) || e.ErrorMessage.Contains("Request body too large", StringComparison.OrdinalIgnoreCase));

    private static bool IsTooLarge(Exception? exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
            if (e is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge })
                return true;
        return false;
    }
}
