using LabDesk.API.Middleware;
using LabDesk.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace LabDesk.Tests.Api;

public sealed class GlobalExceptionHandlerTests
{
    [Theory]
    [InlineData("notFound", StatusCodes.Status404NotFound)]
    [InlineData("conflict", StatusCodes.Status409Conflict)]
    [InlineData("invalidOperation", StatusCodes.Status409Conflict)]
    [InlineData("businessRule", StatusCodes.Status400BadRequest)]
    [InlineData("argument", StatusCodes.Status400BadRequest)]
    [InlineData("forbidden", StatusCodes.Status403Forbidden)]
    public async Task TryHandleAsync_KnownException_UsesExpectedStatus(string kind, int expectedStatus)
    {
        var service = new CapturingProblemDetailsService();
        var handler = CreateHandler(service, Environments.Production);
        var context = CreateContext();

        var handled = await handler.TryHandleAsync(context, CreateKnownException(kind), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(expectedStatus, service.LastContext!.ProblemDetails.Status);
        Assert.Equal(context.TraceIdentifier, service.LastContext.ProblemDetails.Extensions["traceId"]);
        Assert.Equal(context.Request.Path, service.LastContext.ProblemDetails.Instance);
    }

    [Fact]
    public async Task TryHandleAsync_UnknownExceptionOutsideDevelopment_HidesDetails()
    {
        var service = new CapturingProblemDetailsService();
        var handler = CreateHandler(service, Environments.Production);
        var context = CreateContext();

        var handled = await handler.TryHandleAsync(context, new Exception("secret detail"), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, service.LastContext!.ProblemDetails.Status);
        Assert.Equal("Đã xảy ra lỗi hệ thống.", service.LastContext.ProblemDetails.Detail);
        Assert.DoesNotContain("secret", service.LastContext.ProblemDetails.Detail);
    }

    [Fact]
    public async Task TryHandleAsync_UnknownExceptionInDevelopment_ShowsDetails()
    {
        var service = new CapturingProblemDetailsService();
        var handler = CreateHandler(service, Environments.Development);
        var context = CreateContext();

        var handled = await handler.TryHandleAsync(context, new Exception("development detail"), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal("development detail", service.LastContext!.ProblemDetails.Detail);
    }

    private static GlobalExceptionHandler CreateHandler(CapturingProblemDetailsService service, string environmentName)
    {
        return new GlobalExceptionHandler(service, new TestHostEnvironment(environmentName),
            NullLogger<GlobalExceptionHandler>.Instance);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.TraceIdentifier = "trace-123";
        context.Request.Path = "/api/test";
        return context;
    }

    private static Exception CreateKnownException(string kind) => kind switch
    {
        "notFound" => new NotFoundException("missing"),
        "conflict" => new ConflictException("conflict"),
        "invalidOperation" => new InvalidOperationException("invalid state"),
        "businessRule" => new BusinessRuleException("rule"),
        "argument" => new ArgumentException("argument"),
        "forbidden" => new ForbiddenException("forbidden"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private sealed class CapturingProblemDetailsService : IProblemDetailsService
    {
        public ProblemDetailsContext? LastContext { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            LastContext = context;
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            LastContext = context;
            return ValueTask.FromResult(true);
        }
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "LabDesk.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
