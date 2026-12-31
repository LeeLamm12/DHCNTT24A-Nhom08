using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Machines.Dtos;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace LabDesk.Tests.Integration;

public sealed class MachineEndpointsTests
{
    [Fact]
    public async Task Create_Admin_ReturnsCreatedWithLocation_AndGetReturnsMachine()
    {
        using var factory = CreateFactory();
        var lab = AddLab(factory);
        using var client = CreateClient(factory, "Admin");

        using var created = await client.PostAsJsonAsync("/api/machines", new CreateMachineRequest
        {
            Code = "PC-NEW-01",
            LabId = lab.Id
        });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location.Should().NotBeNull();
        using var fetched = await client.GetAsync(created.Headers.Location);
        fetched.StatusCode.Should().Be(HttpStatusCode.OK);
        var machine = await fetched.Content.ReadFromJsonAsync<MachineDto>();
        machine.Should().NotBeNull();
        machine!.Code.Should().Be("PC-NEW-01");
        machine.LabId.Should().Be(lab.Id);
    }

    [Fact]
    public async Task Create_Student_ReturnsForbidden()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "Student");

        using var response = await client.PostAsJsonAsync("/api/machines", new CreateMachineRequest
        {
            Code = "PC-NEW-02",
            LabId = Guid.NewGuid()
        });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Create_BlankCode_ReturnsBadRequest()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "Admin");

        using var response = await client.PostAsJsonAsync("/api/machines", new CreateMachineRequest
        {
            Code = "  ",
            LabId = Guid.NewGuid()
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_EmptyLabId_ReturnsBadRequest()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "Admin");

        using var response = await client.PostAsJsonAsync("/api/machines", new CreateMachineRequest
        {
            Code = "PC-NEW-03",
            LabId = Guid.Empty
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_DuplicateCode_ReturnsConflict()
    {
        using var factory = CreateFactory();
        var lab = AddLab(factory);
        using var client = CreateClient(factory, "Admin");

        using var response = await client.PostAsJsonAsync("/api/machines", new CreateMachineRequest
        {
            Code = "PC-01",
            LabId = lab.Id
        });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_MissingLab_ReturnsNotFound()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "Admin");

        using var response = await client.PostAsJsonAsync("/api/machines", new CreateMachineRequest
        {
            Code = "PC-NEW-04",
            LabId = Guid.NewGuid()
        });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.UseSetting("Database:AutoSeed", "false");
            builder.UseSetting("Database:AutoMigrate", "false");
            builder.UseDefaultServiceProvider(options =>
            {
                options.ValidateOnBuild = false;
                options.ValidateScopes = false;
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ILabRepository>();
                services.RemoveAll<IMachineRepository>();
                services.RemoveAll<IUnitOfWork>();
                services.AddSingleton<InMemoryLabRepository>();
                services.AddSingleton<ILabRepository>(provider =>
                    provider.GetRequiredService<InMemoryLabRepository>());
                services.AddSingleton<InMemoryMachineRepository>();
                services.AddSingleton<IMachineRepository>(provider =>
                    provider.GetRequiredService<InMemoryMachineRepository>());
                services.AddSingleton<IUnitOfWork, NoOpUnitOfWork>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName, _ => { });
            });
        });

    private static Lab AddLab(WebApplicationFactory<Program> factory)
    {
        var lab = Lab.Create("Machine test lab", "Floor 1");
        factory.Services.GetRequiredService<InMemoryLabRepository>().Add(lab);
        return lab;
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory, string role)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", role);
        return client;
    }
}
