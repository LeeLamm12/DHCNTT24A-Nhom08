namespace LabDesk.API.Middleware;

public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string CspValue = "default-src 'none'; frame-ancestors 'none'";
    private const string ReportCspValue =
        "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";

            if (!context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase))
            {
                headers["Content-Security-Policy"] = IsReportPagePath(context.Request.Path)
                    ? ReportCspValue
                    : CspValue;
            }

            if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
            {
                headers["Cache-Control"] = "no-store";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }

    private static bool IsReportPagePath(PathString path)
    {
        return path.Equals("/report", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/report/", StringComparison.OrdinalIgnoreCase);
    }
}
