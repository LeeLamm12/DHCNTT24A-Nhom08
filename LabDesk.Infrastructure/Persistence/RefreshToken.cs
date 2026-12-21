namespace LabDesk.Infrastructure.Persistence;

public sealed class RefreshToken
{
    private RefreshToken() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public string? ReplacedByHash { get; private set; }

    public static RefreshToken Create(Guid userId, string tokenHash, DateTime createdAtUtc, DateTime expiresAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        if (expiresAtUtc <= createdAtUtc)
        {
            throw new ArgumentException("Thời hạn token phải sau lúc tạo.", nameof(expiresAtUtc));
        }

        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = tokenHash,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    public void Revoke(DateTime revokedAtUtc, string? replacedByHash = null)
    {
        RevokedAtUtc ??= revokedAtUtc;
        ReplacedByHash ??= replacedByHash;
    }
}
