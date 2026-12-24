using LabDesk.Application.Auth;
using LabDesk.Infrastructure.Auth;
using LabDesk.Tests.Support;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;

namespace LabDesk.Tests.Infrastructure;

public sealed class JwtTokenServiceTests
{
    [Fact]
    public void CreateAccessToken_ContainsExpectedClaims()
    {
        var settings = new JwtSettings
        {
            Issuer = "LabDesk.Tests",
            Audience = "LabDesk.Tests.Client",
            Secret = "test-secret-with-more-than-thirty-two-bytes-123",
            AccessMinutes = 60
        };
        var now = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
        var service = new JwtTokenService(Options.Create(settings), new ManualClock(now));
        var user = new AuthUser(Guid.NewGuid(), "admin@example.com", "Admin");

        var serializedToken = service.CreateAccessToken(user);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(serializedToken);

        Assert.Equal(settings.Issuer, token.Issuer);
        Assert.Contains(settings.Audience, token.Audiences);
        Assert.Equal(user.Id.ToString(), token.Claims.Single(claim => claim.Type == "sub").Value);
        Assert.Equal(user.Email, token.Claims.Single(claim => claim.Type == "email").Value);
        Assert.Equal(user.Role, token.Claims.Single(claim => claim.Type == "role").Value);
        Assert.False(string.IsNullOrWhiteSpace(token.Claims.Single(claim => claim.Type == "jti").Value));
        Assert.Equal(now.AddMinutes(60).UtcDateTime, token.ValidTo);
    }
}
