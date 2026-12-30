namespace TalentBridge.Startup;

/// <summary>
/// What every answer of the site tells the browser (D125): which places scripts, styles, fonts and pictures may come from,
/// that no other site may show ours in a frame, and that our addresses are not passed on to other sites.
/// </summary>
public static class SecurityHeaders
{
    // Styles: 'unsafe-inline' because the charts set heights with style="...". Pictures: data: for photos and the QR code of
    // two-factor authentication, blob: for the ID images. Fonts: Google Fonts (App.razor).
    // 'self' includes the pages' own live connection.
    public const string ContentPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; "
        + "font-src 'self' https://fonts.gstatic.com; img-src 'self' data: blob:; connect-src 'self'; object-src 'none'; "
        + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        // Just before the answer goes out: the page for an error removes every header that was set before it.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = ContentPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "same-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            return Task.CompletedTask;
        });
        return next(context);
    });
}
