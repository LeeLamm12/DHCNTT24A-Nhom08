using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Interfaces;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace LabDesk.Tests.Integration;

public sealed class SecurityHeadersTests
{
    private const string ExpectedCsp = "default-src 'none'; frame-ancestors 'none'";
    private const string ExpectedReportCsp =
        "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    [Fact]
    public async Task ReportPage_ReturnsOkWithReportCsp()
    {
        using var apiFactory = new ApiFactory();
        using var factory = CreateFactory(apiFactory, "Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/report?token=test-token");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
        AssertBaseSecurityHeaders(response);
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which.Should().Be(ExpectedReportCsp);
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("/report.js");
        html.Should().Contain("/report.css");
        html.Should().NotContain("<style");
        html.Should().NotContain("style=");
    }

    [Theory]
    [InlineData("/report.js")]
    [InlineData("/report.css")]
    public async Task ReportStaticAssets_ReturnOkAndKeepDefaultCsp(string path)
    {
        using var apiFactory = new ApiFactory();
        using var factory = CreateFactory(apiFactory, "Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertBaseSecurityHeaders(response);
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which.Should().Be(ExpectedCsp);
    }

    [Fact]
    public async Task Healthz_SuccessResponse_SetsSecurityHeadersWithoutNoStore()
    {
        using var apiFactory = new ApiFactory();
        using var factory = CreateFactory(apiFactory, "Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/healthz");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertBaseSecurityHeaders(response);
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which.Should().Be(ExpectedCsp);
        (response.Headers.CacheControl?.NoStore ?? false).Should().BeFalse();
    }

    [Fact]
    public async Task ApiSuccessResponse_SetsSecurityHeadersAndCacheControlNoStore()
    {
        using var apiFactory = new ApiFactory
        {
            ConfigureTestServices = services =>
            {
                services.RemoveAll<ILabRepository>();
                services.RemoveAll<IUnitOfWork>();
                services.AddSingleton<InMemoryLabRepository>();
                services.AddSingleton<ILabRepository>(sp => sp.GetRequiredService<InMemoryLabRepository>());
                services.AddSingleton<IUnitOfWork, NoOpUnitOfWork>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName, _ => { });
            }
        };
        using var factory = CreateFactory(apiFactory, "Production");
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Student");

        using var response = await client.GetAsync("/api/labs");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertApiSecurityHeaders(response);
    }

    [Fact]
    public async Task SwaggerUi_SkipsContentSecurityPolicyButKeepsOtherSecurityHeaders()
    {
        using var apiFactory = new ApiFactory();
        using var factory = CreateFactory(apiFactory, "Production", swaggerEnabled: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/index.html");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertBaseSecurityHeaders(response);
        response.Headers.Contains("Content-Security-Policy").Should().BeFalse();
    }

    [Fact]
    public async Task UnauthorizedApiResponse_ErrorResponse_KeepsSecurityHeadersAndNoStore()
    {
        using var apiFactory = new ApiFactory();
        using var factory = CreateFactory(apiFactory, "Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/users");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        AssertApiSecurityHeaders(response);
    }

    [Fact]
    public async Task Request_WithUnknownOrigin_DoesNotReturnAccessControlAllowOrigin()
    {
        using var apiFactory = new ApiFactory();
        using var factory = CreateFactory(apiFactory, "Production");
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/healthz");
        request.Headers.Add("Origin", "https://evil.example");

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Fact]
    public async Task UnhandledException_InProduction_HidesExceptionDetailsAndKeepsSecurityHeaders()
    {
        const string secretMessage = "sensitive-internal-secret-12345";
        var throwingIdentity = new Mock<IIdentityService>();
        throwingIdentity
            .Setup(service => service.FindByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception(secretMessage));

        using var apiFactory = new ApiFactory
        {
            ConfigureTestServices = services =>
            {
                services.RemoveAll<IIdentityService>();
                services.AddSingleton(throwingIdentity.Object);
            }
        };
        using var factory = CreateFactory(apiFactory, "Production");
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { Email = "user@example.com", Password = "Password123!" });

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        AssertApiSecurityHeaders(response);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain(secretMessage);
        body.Should().NotContain("System.Exception");
        body.Should().NotContain("FindByEmailAsync");
        body.Should().NotContain("stackTrace");
    }

    private static WebApplicationFactory<Program> CreateFactory(
        ApiFactory apiFactory,
        string environment,
        bool swaggerEnabled = false)
    {
        var previousConfigure = apiFactory.ConfigureTestServices;
        apiFactory.ConfigureTestServices = services =>
        {
            // TODO: remove when the production ISlaPolicy (KH-05) is registered.
            services.AddSingleton<ISlaPolicy, TestSlaPolicy>();
            previousConfigure?.Invoke(services);
        };

        return apiFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("Database:AutoSeed", "false");
            builder.UseSetting("Database:AutoMigrate", "false");
            builder.UseSetting("Swagger:Enabled", swaggerEnabled ? "true" : "false");
        });
    }

    private static void AssertBaseSecurityHeaders(HttpResponseMessage response)
    {
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle().Which.Should().Be("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().ContainSingle().Which.Should().Be("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle().Which.Should().Be("no-referrer");
    }

    private static void AssertApiSecurityHeaders(HttpResponseMessage response)
    {
        AssertBaseSecurityHeaders(response);
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle().Which.Should().Be(ExpectedCsp);
        response.Headers.CacheControl.Should().NotBeNull();
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }
}
