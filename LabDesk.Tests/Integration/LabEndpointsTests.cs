using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Domain.Interfaces;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LabDesk.Tests.Integration;

public sealed class LabEndpointsTests
{
    static LabEndpointsTests()
    {
        Environment.SetEnvironmentVariable(
            "JwtSettings__Secret", "test-only-jwt-secret-with-at-least-thirty-two-bytes");
    }

    private static WebApplicationFactory<Program> CreateFactory()
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            TestHostLogging.DisableProviders(builder);
            builder.UseSetting("Database:AutoSeed", "false");
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = false;
                options.ValidateScopes = false;
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ILabRepository>();
                services.RemoveAll<IUnitOfWork>();
                services.AddSingleton<InMemoryLabRepository>();
                services.AddSingleton<ILabRepository>(provider => provider.GetRequiredService<InMemoryLabRepository>());
                services.AddSingleton<IUnitOfWork, NoOpUnitOfWork>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, _ => { });
            });
        });
    }

    [Fact]
    public async Task List_AuthenticatedUser_ReturnsOk()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        AuthenticateAs(client, "Student");

        using var response = await client.GetAsync("/api/labs");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Create_Admin_ReturnsCreatedWithLocation_AndThenGetReturnsLab()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        AuthenticateAs(client, "Admin");

        using var created = await client.PostAsJsonAsync("/api/labs", new CreateLabRequest
        {
            Name = "Room 1",
            Location = "Floor 2"
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location.Should().NotBeNull();
        using var fetched = await client.GetAsync(created.Headers.Location);
        fetched.StatusCode.Should().Be(HttpStatusCode.OK);
        var lab = await fetched.Content.ReadFromJsonAsync<LabResponse>();
        lab!.Name.Should().Be("Room 1");
    }

    [Fact]
    public async Task Create_NonAdmin_ReturnsForbidden()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        AuthenticateAs(client, "Student");

        using var response = await client.PostAsJsonAsync("/api/labs", new CreateLabRequest { Name = "Room 1" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Delete_Admin_ReturnsNoContent()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        AuthenticateAs(client, "Admin");
        using var created = await client.PostAsJsonAsync("/api/labs", new CreateLabRequest { Name = "Room 1" });
        var lab = await created.Content.ReadFromJsonAsync<LabResponse>();

        using var deleted = await client.DeleteAsync($"/api/labs/{lab!.Id}");

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static void AuthenticateAs(HttpClient client, string role) =>
        client.DefaultRequestHeaders.Add("X-Test-Role", role);

    private sealed record LabResponse(Guid Id, string Name, string Location);
}
