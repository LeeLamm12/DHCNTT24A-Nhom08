using LabDesk.Application.Auth;

namespace LabDesk.Application.Abstractions;

public interface IJwtTokenService
{
    string CreateAccessToken(AuthUser user);
}
