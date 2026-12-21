using System.Security.Claims;
using LabDesk.Application.Common;

namespace LabDesk.API.Security;

public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid UserId
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.User.FindFirstValue("sub");
            return Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
        }
    }

    public string Role => httpContextAccessor.HttpContext?.User.FindFirstValue("role") ?? string.Empty;
}
