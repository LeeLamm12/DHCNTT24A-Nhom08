using System.Security.Cryptography;
using System.Text;

namespace LabDesk.Application.Auth;

public static class RefreshTokenHash
{
    public static string Compute(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
