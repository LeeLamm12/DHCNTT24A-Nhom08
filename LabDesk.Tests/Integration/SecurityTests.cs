using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.Application.Common;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using LabDesk.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LabDesk.Tests.Integration;

public sealed class SecurityTests
{
    [Fact]
    public async Task ChangeStatus_OtherStudentsTicket_ReturnsNotFoundAndLeavesTicketUnchanged()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var studentAToken = await RegisterAndLoginAsync(host, "student-a@example.com", "Student A");
        var studentBToken = await RegisterAndLoginAsync(host, "student-b@example.com", "Student B");
        var createdTicket = await CreateTicketAsync(host, studentAToken, machineId, "Monitor blank");

        using var changeResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Patch,
            $"/api/tickets/{createdTicket.Id}/status",
            studentBToken,
            new ChangeTicketStatusRequest { Status = TicketStatus.Cancelled });

        changeResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var getResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Get,
            $"/api/tickets/{createdTicket.Id}",
            studentAToken);
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var fetched = await getResponse.Content.ReadFromJsonAsync<TicketDto>();
        fetched.Should().NotBeNull();
        fetched!.Status.Should().Be(TicketStatus.New);
    }

    [Fact]
    public async Task ListTickets_AsStudentB_DoesNotContainStudentATicket()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var machineId = await SeedMachineAsync(host);
        var studentAToken = await RegisterAndLoginAsync(host, "owner@example.com", "Student A");
        var studentBToken = await RegisterAndLoginAsync(host, "other@example.com", "Student B");
        var createdTicket = await CreateTicketAsync(host, studentAToken, machineId, "Keyboard broken");

        using var listResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Get,
            "/api/tickets",
            studentBToken);

        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await listResponse.Content.ReadFromJsonAsync<PagedResult<TicketSummaryDto>>();
        page.Should().NotBeNull();
        page!.Items.Should().NotContain(item => item.Id == createdTicket.Id);
    }

    [Fact]
    public async Task Register_WithRoleAdminInPayload_CreatesStudentAndDeniesUsersEndpoint()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        const string email = "mass-assign@example.com";
        var password = IdentityApiTestHost.NewPassword();

        using var registerResponse = await host.Client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password, fullName = "Attacker User", role = Roles.Admin });

        registerResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var registered = await registerResponse.Content.ReadFromJsonAsync<RegisterResponse>();
        registered.Should().NotBeNull();
        registered!.Role.Should().Be(Roles.Student);

        var tokens = await host.LoginForTokensAsync(email, password);
        using var usersResponse = await SendWithBearerAsync(
            host.Client,
            HttpMethod.Get,
            "/api/users",
            tokens.AccessToken);
        usersResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetUsers_AdminTokenSignedWithDifferentKey_ReturnsUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var jwtSettings = GetJwtSettings(host);
        var wrongKey = Encoding.UTF8.GetBytes($"wrong-key-{Guid.NewGuid():N}-{Guid.NewGuid():N}");
        var forgedToken = CreateSignedToken(
            jwtSettings.Issuer,
            jwtSettings.Audience,
            wrongKey,
            Roles.Admin,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(30));

        using var response = await SendWithBearerAsync(host.Client, HttpMethod.Get, "/api/users", forgedToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Control: same token shape, not expired, must be accepted.
        var validToken = CreateSignedToken(
            jwtSettings.Issuer,
            jwtSettings.Audience,
            Encoding.UTF8.GetBytes(jwtSettings.Secret),
            Roles.Admin,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(30));
        using var validResponse = await SendWithBearerAsync(host.Client, HttpMethod.Get, "/api/users", validToken);
        validResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetUsers_TamperedStudentTokenRoleClaim_ReturnsUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        host.Clock.SetUtcNow(DateTimeOffset.UtcNow);
        var studentToken = await RegisterAndLoginAsync(host, "tamper@example.com", "Student User");
        var parts = studentToken.Split('.');
        parts.Should().HaveCount(3);

        var payloadJson = JsonNode.Parse(Base64UrlEncoder.Decode(parts[1]))!.AsObject();
        payloadJson[AppClaims.Role] = Roles.Admin;
        var tamperedPayload = Base64UrlEncoder.Encode(payloadJson.ToJsonString());
        var tamperedToken = $"{parts[0]}.{tamperedPayload}.{parts[2]}";

        using var response = await SendWithBearerAsync(host.Client, HttpMethod.Get, "/api/users", tamperedToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetUsers_UnsignedAdminTokenAlgNone_ReturnsUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var jwtSettings = GetJwtSettings(host);
        var now = DateTimeOffset.UtcNow;
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var payload = Base64UrlEncoder.Encode(JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["iss"] = jwtSettings.Issuer,
            ["aud"] = jwtSettings.Audience,
            [AppClaims.Sub] = Guid.NewGuid().ToString(),
            [AppClaims.Email] = "admin@example.com",
            [AppClaims.Role] = Roles.Admin,
            [AppClaims.Jti] = Guid.NewGuid().ToString("N"),
            ["nbf"] = now.AddMinutes(-1).ToUnixTimeSeconds(),
            ["exp"] = now.AddMinutes(30).ToUnixTimeSeconds()
        }));
        var unsignedToken = $"{header}.{payload}.";

        using var response = await SendWithBearerAsync(host.Client, HttpMethod.Get, "/api/users", unsignedToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetUsers_ExpiredAdminToken_ReturnsUnauthorized()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        var jwtSettings = GetJwtSettings(host);
        var expiredToken = CreateSignedToken(
            jwtSettings.Issuer,
            jwtSettings.Audience,
            Encoding.UTF8.GetBytes(jwtSettings.Secret),
            Roles.Admin,
            DateTime.UtcNow.AddMinutes(-30),
            DateTime.UtcNow.AddMinutes(-5));

        using var response = await SendWithBearerAsync(host.Client, HttpMethod.Get, "/api/users", expiredToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_EleventhRequestWithCorrectPasswordAfterTenFailures_ReturnsTooManyRequests()
    {
        await using var host = await IdentityApiTestHost.CreateAsync();
        const string email = "bruteforce@example.com";
        var correctPassword = IdentityApiTestHost.NewPassword();
        await host.CreateIdentityUserAsync(email, correctPassword, "Target User", Roles.Student);

        for (var i = 0; i < 10; i++)
        {
            using var failedAttempt = await host.LoginAsync(email, IdentityApiTestHost.NewPassword());
            failedAttempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        using var eleventhWithCorrectPassword = await host.LoginAsync(email, correctPassword);

        eleventhWithCorrectPassword.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private static async Task<Guid> SeedMachineAsync(IdentityApiTestHost host)
    {
        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lab = Lab.Create("Security Lab", "Floor 1");
        var machine = Machine.Create("PC-SEC-01", lab.Id);
        dbContext.Labs.Add(lab);
        dbContext.Machines.Add(machine);
        await dbContext.SaveChangesAsync();
        return machine.Id;
    }

    private static async Task<string> RegisterAndLoginAsync(IdentityApiTestHost host, string email, string fullName)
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
                Description = "Ticket created for security test"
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

    private static JwtSettings GetJwtSettings(IdentityApiTestHost host) =>
        host.Services.GetRequiredService<IOptions<JwtSettings>>().Value;

    private static string CreateSignedToken(
        string issuer,
        string audience,
        byte[] signingKey,
        string role,
        DateTime notBeforeUtc,
        DateTime expiresUtc)
    {
        var claims = new[]
        {
            new Claim(AppClaims.Sub, Guid.NewGuid().ToString()),
            new Claim(AppClaims.Email, "admin@example.com"),
            new Claim(AppClaims.Role, role),
            new Claim(AppClaims.Jti, Guid.NewGuid().ToString("N"))
        };
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(signingKey),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: notBeforeUtc,
            expires: expiresUtc,
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed record RegisterResponse(Guid Id, string Email, string Role);
}
