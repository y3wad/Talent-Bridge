namespace backend.Common;

/// <summary>
/// What every answer of the API tells a browser (D125): take the content type as it is, show nothing of it as a page or in
/// a frame, and keep no copy. An endpoint that sets its own Cache-Control keeps it.
/// </summary>
public static class SecurityHeaders
{
    public const string ContentPolicy = "default-src 'none'; frame-ancestors 'none'";

    public static IApplicationBuilder UseTalentBridgeSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        // Just before the answer goes out: the error handler removes every header that was set before it.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            if (!context.Request.Path.StartsWithSegments("/swagger")) // a page of its own, in Development only (D61)
                headers.ContentSecurityPolicy = ContentPolicy;
            if (headers.CacheControl.Count == 0)
                headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        return next(context);
    });
}
