using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Integration;

public sealed class InputValidationTests
{
    [Fact]
    public async Task AddComment_ScriptTagInContent_ReturnsBadRequest()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var token = await RegisterAndLoginAsync(host, "comment-xss@example.com", "Comment User");
        var ticket = await CreateTicketAsync(host, token, machineId, "Valid title", "Valid description");

        // Act
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{ticket.Id}/comments",
            token,
            new AddTicketCommentRequest { Content = "<script>alert(1)</script>" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateTicket_ScriptTagInTitle_ReturnsBadRequest()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var token = await RegisterAndLoginAsync(host, "title-xss@example.com", "Ticket User");

        // Act
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            "/api/tickets",
            token,
            new CreateTicketRequest
            {
                MachineId = machineId,
                Category = IssueCategory.Hardware,
                Priority = Priority.Normal,
                Title = "<script>alert(1)</script>",
                Description = "Valid description"
            });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateTicketAndAddComment_LessThanComparison_IsAccepted()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var token = await RegisterAndLoginAsync(host, "safe-text@example.com", "Safe User");
        const string safeText = "temp < 50";

        // Act
        using var ticketResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            "/api/tickets",
            token,
            new CreateTicketRequest
            {
                MachineId = machineId,
                Category = IssueCategory.Hardware,
                Priority = Priority.Normal,
                Title = safeText,
                Description = safeText
            });
        ticketResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var ticket = await ticketResponse.Content.ReadFromJsonAsync<TicketDto>();
        ticket.Should().NotBeNull();

        using var commentResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{ticket!.Id}/comments",
            token,
            new AddTicketCommentRequest { Content = safeText });

        // Assert
        ticket.Title.Should().Be(safeText);
        commentResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var comment = await commentResponse.Content.ReadFromJsonAsync<TicketCommentDto>();
        comment.Should().NotBeNull();
        comment!.Content.Should().Be(safeText);
    }

    private static async Task<Guid> SeedMachineAsync(IdentityApiTestHost host)
    {
        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lab = Lab.Create("Validation Lab", "Floor 1");
        var machine = Machine.Create("PC-VAL-01", lab.Id);
        dbContext.Labs.Add(lab);
        dbContext.Machines.Add(machine);
        await dbContext.SaveChangesAsync();
        return machine.Id;
    }

    private static async Task<string> RegisterAndLoginAsync(
        IdentityApiTestHost host,
        string email,
        string fullName)
    {
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, fullName);
        registered.StatusCode.Should().Be(HttpStatusCode.Created);
        var tokens = await host.LoginForTokensAsync(email, password);
        return tokens.AccessToken;
    }

    private static async Task<TicketDto> CreateTicketAsync(
        IdentityApiTestHost host,
        string accessToken,
        Guid machineId,
        string title,
        string description)
    {
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            "/api/tickets",
            accessToken,
            new CreateTicketRequest
            {
                MachineId = machineId,
                Category = IssueCategory.Hardware,
                Priority = Priority.Normal,
                Title = title,
                Description = description
            });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var ticket = await response.Content.ReadFromJsonAsync<TicketDto>();
        ticket.Should().NotBeNull();
        return ticket!;
    }

    private static async Task<HttpResponseMessage> SendWithBearerAsync(
        HttpClient client,
        HttpMethod method,
        string requestUri,
        string accessToken,
        object body)
    {
        using var request = new HttpRequestMessage(method, requestUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
}
