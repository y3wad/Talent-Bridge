using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace backend.Common;

/// <summary>
/// One error format for clients (D72). Every error answer is a ProblemDetails body with a <c>traceId</c>. An
/// unexpected exception answers 500 with a plain title and nothing about the exception; the exception itself is
/// logged with the same trace id, so a user can quote it and staff can find it. Development keeps the developer
/// exception page instead.
/// </summary>
public static class ErrorHandling
{
    public const string ServerErrorTitle = "Something went wrong on our side. Try again later.";

    /// <summary>The id that ties an answer to its log entries.</summary>
    public static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;

    public static IServiceCollection AddTalentBridgeErrors(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions["traceId"] = TraceId(context.HttpContext);
            // Not a 503: only the API itself answers it, with a text for the user, for example when no email can be sent (D100).
            if (context.ProblemDetails.Status is >= StatusCodes.Status500InternalServerError and not StatusCodes.Status503ServiceUnavailable)
            {
                context.ProblemDetails.Title = ServerErrorTitle;
                context.ProblemDetails.Detail = null;
            }
        });
        services.AddExceptionHandler<LoggingExceptionHandler>();
        return services;
    }

    /// <summary>Outside Development: unexpected exceptions and bodiless error codes answer ProblemDetails.</summary>
    public static WebApplication UseTalentBridgeErrors(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
            return app;
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }

    /// <summary>Logs the exception with the trace id, then answers a 500 ProblemDetails without its details.</summary>
    private sealed class LoggingExceptionHandler(IProblemDetailsService problems, ILogger<LoggingExceptionHandler> logger) : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
        {
            if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
                return true; // the client went away; nothing to answer or report

            logger.LogError(exception, "Unhandled error on {Method} {Path}; trace id {TraceId}.",
                context.Request.Method, context.Request.Path, TraceId(context));
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            return await problems.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails { Status = StatusCodes.Status500InternalServerError, Title = ServerErrorTitle }
            });
        }
    }
}
