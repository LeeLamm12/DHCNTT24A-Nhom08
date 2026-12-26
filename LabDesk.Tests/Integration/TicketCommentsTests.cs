using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Common;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Integration;

public sealed class TicketCommentsTests
{
    [Fact]
    public async Task AddComment_ValidRequest_ReturnsCreatedWithTrimmedContentAndCurrentUserAuthor()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var (studentId, studentToken) = await RegisterAndLoginAsync(host, "author@example.com", "Author Student");
        var ticket = await CreateTicketAsync(host, studentToken, machineId, "Mouse issue");
        var spoofedAuthorId = Guid.NewGuid();

        // Act
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{ticket.Id}/comments",
            studentToken,
            new { content = "  Đã kiểm tra dây cắm.  ", authorId = spoofedAuthorId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var comment = await response.Content.ReadFromJsonAsync<TicketCommentDto>();
        comment.Should().NotBeNull();
        comment!.Id.Should().NotBeEmpty();
        comment.TicketId.Should().Be(ticket.Id);
        comment.AuthorId.Should().Be(studentId);
        comment.AuthorId.Should().NotBe(spoofedAuthorId);
        comment.Content.Should().Be("Đã kiểm tra dây cắm.");
    }

    [Fact]
    public async Task AddComment_EmptyContent_ReturnsBadRequest()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var (_, studentToken) = await RegisterAndLoginAsync(host, "empty@example.com", "Empty Student");
        var ticket = await CreateTicketAsync(host, studentToken, machineId, "Screen issue");

        // Act
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{ticket.Id}/comments",
            studentToken,
            new AddTicketCommentRequest { Content = "   " });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AddComment_ContentTooLong_ReturnsBadRequest()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var (_, studentToken) = await RegisterAndLoginAsync(host, "long@example.com", "Long Student");
        var ticket = await CreateTicketAsync(host, studentToken, machineId, "Keyboard issue");
        var tooLongContent = new string('a', TicketComment.MaxContentLength + 1);

        // Act
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{ticket.Id}/comments",
            studentToken,
            new AddTicketCommentRequest { Content = tooLongContent });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AddComment_OtherUsersTicket_ReturnsNotFound()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var (_, studentAToken) = await RegisterAndLoginAsync(host, "owner@example.com", "Student A");
        var (_, studentBToken) = await RegisterAndLoginAsync(host, "other@example.com", "Student B");
        var ticket = await CreateTicketAsync(host, studentAToken, machineId, "Private ticket");

        // Act
        using var postResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{ticket.Id}/comments",
            studentBToken,
            new AddTicketCommentRequest { Content = "Should not be allowed" });
        using var getResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Get,
            $"/api/tickets/{ticket.Id}/comments",
            studentBToken);

        // Assert
        postResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AddComment_MissingTicket_ReturnsNotFound()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var (_, studentToken) = await RegisterAndLoginAsync(host, "missing@example.com", "Missing Student");
        var missingTicketId = Guid.NewGuid();

        // Act
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{missingTicketId}/comments",
            studentToken,
            new AddTicketCommentRequest { Content = "Comment on missing ticket" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ListComments_MultipleComments_ReturnsPagedOldestFirst()
    {
        // Arrange
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var (_, studentToken) = await RegisterAndLoginAsync(host, "paging@example.com", "Paging Student");
        var ticket = await CreateTicketAsync(host, studentToken, machineId, "Network issue");

        await AddCommentAsync(host, studentToken, ticket.Id, "First");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await AddCommentAsync(host, studentToken, ticket.Id, "Second");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await AddCommentAsync(host, studentToken, ticket.Id, "Third");

        // Act
        using var page1Response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Get,
            $"/api/tickets/{ticket.Id}/comments?page=1&pageSize=2",
            studentToken);
        using var page2Response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Get,
            $"/api/tickets/{ticket.Id}/comments?page=2&pageSize=2",
            studentToken);

        // Assert
        page1Response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page1 = await page1Response.Content.ReadFromJsonAsync<PagedResult<TicketCommentDto>>();
        page1.Should().NotBeNull();
        page1!.TotalCount.Should().Be(3);
        page1.Page.Should().Be(1);
        page1.PageSize.Should().Be(2);
        page1.Items.Select(item => item.Content).Should().Equal("First", "Second");

        page2Response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page2 = await page2Response.Content.ReadFromJsonAsync<PagedResult<TicketCommentDto>>();
        page2.Should().NotBeNull();
        page2!.TotalCount.Should().Be(3);
        page2.Page.Should().Be(2);
        page2.PageSize.Should().Be(2);
        page2.Items.Select(item => item.Content).Should().Equal("Third");
    }

    private static async Task<Guid> SeedMachineAsync(IdentityApiTestHost host)
    {
        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lab = Lab.Create("Comments Lab", "Floor 1");
        var machine = Machine.Create("PC-CMT-01", lab.Id);
        dbContext.Labs.Add(lab);
        dbContext.Machines.Add(machine);
        await dbContext.SaveChangesAsync();
        return machine.Id;
    }

    private static async Task<(Guid UserId, string AccessToken)> RegisterAndLoginAsync(
        IdentityApiTestHost host,
        string email,
        string fullName)
    {
        var password = IdentityApiTestHost.NewPassword();
        using var registered = await host.RegisterAsync(email, password, fullName);
        registered.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdUser = await registered.Content.ReadFromJsonAsync<RegisterResponse>();
        createdUser.Should().NotBeNull();
        var tokens = await host.LoginForTokensAsync(email, password);
        return (createdUser!.Id, tokens.AccessToken);
    }

    private static async Task<TicketDto> CreateTicketAsync(
        IdentityApiTestHost host,
        string accessToken,
        Guid machineId,
        string title)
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
                Description = "Ticket created for comment test"
            });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var ticket = await response.Content.ReadFromJsonAsync<TicketDto>();
        ticket.Should().NotBeNull();
        return ticket!;
    }

    private static async Task AddCommentAsync(
        IdentityApiTestHost host,
        string accessToken,
        Guid ticketId,
        string content)
    {
        using var response = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Post,
            $"/api/tickets/{ticketId}/comments",
            accessToken,
            new AddTicketCommentRequest { Content = content });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private static async Task<HttpResponseMessage> SendWithBearerAsync(
        HttpClient client,
        HttpMethod method,
        string requestUri,
        string accessToken,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, requestUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    private sealed record RegisterResponse(Guid Id, string Email, string Role);
}
