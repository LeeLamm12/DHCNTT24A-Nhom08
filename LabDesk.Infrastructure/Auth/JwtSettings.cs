using System.Text;

namespace LabDesk.Infrastructure.Auth;

public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";

    public string Issuer { get; set; } = "LabDesk";
    public string Audience { get; set; } = "LabDesk.Api";
    public string Secret { get; set; } = string.Empty;
    public int AccessMinutes { get; set; } = 60;

    public bool IsValid => !string.IsNullOrWhiteSpace(Issuer) &&
                           !string.IsNullOrWhiteSpace(Audience) &&
                           !string.IsNullOrEmpty(Secret) && Encoding.UTF8.GetByteCount(Secret) >= 32 &&
                           AccessMinutes > 0;

    public void Validate()
    {
        if (!IsValid)
        {
            throw new InvalidOperationException(
                "JwtSettings is invalid. Configure Issuer, Audience, AccessMinutes, and a Secret of at least 32 bytes.");
        }
    }
}
