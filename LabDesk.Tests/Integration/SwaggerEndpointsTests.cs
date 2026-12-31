using System.Net;
using System.Text.Json;
using FluentAssertions;
using LabDesk.Application.Tickets;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Integration;

public sealed class SwaggerEndpointsTests
{
    static SwaggerEndpointsTests()
    {
        Environment.SetEnvironmentVariable(
            "JwtSettings__Secret", "test-only-jwt-secret-with-at-least-thirty-two-bytes");
    }

    [Fact]
    public async Task OpenApiDocument_EnabledInProduction_ReturnsOkWithBearerSecurityScheme()
    {
        using var factory = CreateFactory("Production", swaggerEnabled: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        root.TryGetProperty("security", out _).Should().BeFalse();

        var bearerScheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        bearerScheme.GetProperty("scheme").GetString().Should().Be("bearer");

        var paths = root.GetProperty("paths");
        var loginPost = paths.GetProperty("/api/auth/login").GetProperty("post");
        loginPost.TryGetProperty("security", out _).Should().BeFalse();

        var usersGetSecurity = paths.GetProperty("/api/users").GetProperty("get").GetProperty("security");
        usersGetSecurity.EnumerateArray()
            .Any(requirement => requirement.TryGetProperty("Bearer", out _))
            .Should().BeTrue();
    }

    [Fact]
    public async Task SwaggerUi_EnabledInProduction_ReturnsOk()
    {
        using var factory = CreateFactory("Production", swaggerEnabled: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/swagger/index.html");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OpenApiAndSwaggerUi_DisabledInProduction_ReturnNotFound()
    {
        using var factory = CreateFactory("Production", swaggerEnabled: false);
        using var client = factory.CreateClient();

        using var openApiResponse = await client.GetAsync("/openapi/v1.json");
        using var swaggerUiResponse = await client.GetAsync("/swagger/index.html");

        openApiResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        swaggerUiResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OpenApiDocument_InDevelopmentWithoutFlag_ReturnsOk()
    {
        using var factory = CreateFactory("Development", swaggerEnabled: null);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static WebApplicationFactory<Program> CreateFactory(string environment, bool? swaggerEnabled) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            TestHostLogging.DisableProviders(builder);
            builder.UseEnvironment(environment);
            builder.UseSetting("Database:AutoSeed", "false");
            builder.UseSetting("Database:AutoMigrate", "false");
            if (swaggerEnabled.HasValue)
            {
                builder.UseSetting("Swagger:Enabled", swaggerEnabled.Value ? "true" : "false");
            }

            builder.ConfigureTestServices(services =>
            {
                // TODO: remove when the production ISlaPolicy (KH-05) is registered.
                services.AddSingleton<ISlaPolicy, TestSlaPolicy>();
            });
        });
}
