using System.Security.Claims;
using LabDesk.API.Security;
using Microsoft.AspNetCore.Http;

namespace LabDesk.Tests.Api;

public sealed class CurrentUserTests
{
    [Fact]
    public void CurrentUser_WithSubAndRoleClaims_ReturnsIdentityValues()
    {
        var userId = Guid.NewGuid();
        var contextAccessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("sub", userId.ToString()),
                    new Claim("role", "Admin")
                ], "test"))
            }
        };

        var currentUser = new CurrentUser(contextAccessor);

        Assert.Equal(userId, currentUser.UserId);
        Assert.Equal("Admin", currentUser.Role);
    }
}
