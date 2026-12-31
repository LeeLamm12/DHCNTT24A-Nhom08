using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Tests.Support;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LabDesk.Tests.Integration;

public sealed class TicketEndpointsTests
{
    static TicketEndpointsTests()
    {
        Environment.SetEnvironmentVariable(
            "JwtSettings__Secret", "test-only-jwt-secret-with-at-least-thirty-two-bytes");
    }

    [Fact]
    public async Task Create_ThenCancelOwnTicket_ReturnsCreatedAndOk()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "Student", Guid.NewGuid());
        var machineId = factory.Services.GetRequiredService<InMemoryMachineRepository>().DefaultMachineId;
        using var created = await client.PostAsJsonAsync("/api/tickets", new CreateTicketRequest
        {
            MachineId = machineId,
            Category = IssueCategory.Hardware,
            Priority = Priority.Normal,
            Title = "Screen issue",
            Description = "The screen is blank"
        });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var ticket = await created.Content.ReadFromJsonAsync<TicketResponse>();

        using var cancelled = await client.PatchAsJsonAsync($"/api/tickets/{ticket!.Id}/status",
            new ChangeTicketStatusRequest { Status = TicketStatus.Cancelled });

        cancelled.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetById_OtherReporter_ReturnsNotFound()
    {
        using var factory = CreateFactory();
        var reporterId = Guid.NewGuid();
        var machineId = factory.Services.GetRequiredService<InMemoryMachineRepository>().DefaultMachineId;
        using var reporter = CreateClient(factory, "Student", reporterId);
        using var created = await reporter.PostAsJsonAsync("/api/tickets", new CreateTicketRequest
        {
            MachineId = machineId,
            Category = IssueCategory.Software,
            Priority = Priority.Normal,
            Title = "App issue",
            Description = "The application does not start"
        });
        var ticket = await created.Content.ReadFromJsonAsync<TicketResponse>();
        using var otherReporter = CreateClient(factory, "Student", Guid.NewGuid());

        using var response = await otherReporter.GetAsync($"/api/tickets/{ticket!.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetById_MissingTicket_ReturnsNotFound()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "Student", Guid.NewGuid());

        using var response = await client.GetAsync($"/api/tickets/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ChangePriority_Reporter_ReturnsForbidden()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory, "Student", Guid.NewGuid());
        var machineId = factory.Services.GetRequiredService<InMemoryMachineRepository>().DefaultMachineId;
        using var created = await client.PostAsJsonAsync("/api/tickets", new CreateTicketRequest
        {
            MachineId = machineId,
            Category = IssueCategory.Network,
            Priority = Priority.Low,
            Title = "Network issue",
            Description = "No connection"
        });
        var ticket = await created.Content.ReadFromJsonAsync<TicketResponse>();

        using var response = await client.PatchAsJsonAsync($"/api/tickets/{ticket!.Id}",
            new ChangeTicketPriorityRequest { Priority = Priority.High });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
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
                services.RemoveAll<ITicketRepository>();
                services.RemoveAll<IMachineRepository>();
                services.RemoveAll<IUnitOfWork>();
                services.RemoveAll<ISlaPolicy>();
                services.RemoveAll<IUserDirectory>();
                services.AddSingleton<InMemoryTicketRepository>();
                services.AddSingleton<ITicketRepository>(provider => provider.GetRequiredService<InMemoryTicketRepository>());
                services.AddSingleton<InMemoryMachineRepository>();
                services.AddSingleton<IMachineRepository>(provider => provider.GetRequiredService<InMemoryMachineRepository>());
                services.AddSingleton<IUnitOfWork, NoOpUnitOfWork>();
                services.AddSingleton<ISlaPolicy, TestSlaPolicy>();
                services.AddSingleton<IUserDirectory, InMemoryUserDirectory>();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName, _ => { });
            });
        });

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory, string role, Guid userId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", role);
        client.DefaultRequestHeaders.Add("X-Test-User", userId.ToString());
        return client;
    }

    private sealed record TicketResponse(Guid Id, string Code, Guid MachineId);
}
