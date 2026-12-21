using LabDesk.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LabDesk.API.Middleware;

public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, title, detail) = MapException(exception, environment.IsDevelopment());
        var problemDetails = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for request {TraceId}", httpContext.TraceIdentifier);
        }
        else
        {
            logger.LogWarning("Request {TraceId} failed with {StatusCode}: {Detail}",
                httpContext.TraceIdentifier, status, detail);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception
        }).ConfigureAwait(false);
    }

    private static (int Status, string Title, string Detail) MapException(Exception exception, bool isDevelopment)
    {
        return exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not Found", exception.Message),
            ConflictException or InvalidOperationException =>
                (StatusCodes.Status409Conflict, "Conflict", exception.Message),
            BusinessRuleException or ArgumentException =>
                (StatusCodes.Status400BadRequest, "Bad Request", exception.Message),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden", exception.Message),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error",
                isDevelopment ? exception.Message : "Đã xảy ra lỗi hệ thống.")
        };
    }
}
