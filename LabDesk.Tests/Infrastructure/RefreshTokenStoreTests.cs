using FluentAssertions;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Auth;
using LabDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LabDesk.Tests.Infrastructure;

public sealed class RefreshTokenStoreTests
{
    private static readonly DateTime CreatedAt = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExpiresAt = CreatedAt.AddDays(7);

    [Fact]
    public async Task AddAndFindByHash_ExistingToken_ReturnsMatchingRecord()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(CreatedAt, seedRoles: false);
        var userId = Guid.NewGuid();
        var hash = RefreshTokenHash.Compute("token-alpha");
        var record = new RefreshTokenRecord(Guid.NewGuid(), userId, hash, CreatedAt, ExpiresAt, null, null);

        await host.RefreshTokenStore.AddAsync(record);
        await host.UnitOfWork.SaveChangesAsync();

        using var readScope = host.CreateScope();
        var reader = readScope.ServiceProvider.GetRequiredService<IRefreshTokenStore>();
        var found = await reader.FindByHashAsync(hash);

        found.Should().NotBeNull();
        found!.UserId.Should().Be(userId);
        found.TokenHash.Should().Be(hash);
        found.CreatedAtUtc.Should().Be(CreatedAt);
        found.ExpiresAtUtc.Should().Be(ExpiresAt);
        found.RevokedAtUtc.Should().BeNull();
        found.ReplacedByHash.Should().BeNull();
    }

    [Fact]
    public async Task FindByHash_UnknownHash_ReturnsNull()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(CreatedAt, seedRoles: false);

        var found = await host.RefreshTokenStore.FindByHashAsync(RefreshTokenHash.Compute("does-not-exist"));

        found.Should().BeNull();
    }

    [Fact]
    public async Task Revoke_ExistingToken_SetsRevokedAtUtcAndReplacedByHash()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(CreatedAt, seedRoles: false);
        var hash = RefreshTokenHash.Compute("token-old");
        var replacedHash = RefreshTokenHash.Compute("token-new");
        var revokedAt = CreatedAt.AddHours(2);

        await host.RefreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), Guid.NewGuid(), hash, CreatedAt, ExpiresAt, null, null));
        await host.UnitOfWork.SaveChangesAsync();

        await host.RefreshTokenStore.RevokeAsync(hash, revokedAt, replacedHash);
        await host.UnitOfWork.SaveChangesAsync();

        using var readScope = host.CreateScope();
        var reader = readScope.ServiceProvider.GetRequiredService<IRefreshTokenStore>();
        var found = await reader.FindByHashAsync(hash);

        found.Should().NotBeNull();
        found!.RevokedAtUtc.Should().Be(revokedAt);
        found.ReplacedByHash.Should().Be(replacedHash);
    }

    [Fact]
    public async Task Revoke_UnknownHash_DoesNotThrow()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(CreatedAt, seedRoles: false);

        var act = () => host.RefreshTokenStore.RevokeAsync(RefreshTokenHash.Compute("missing"), CreatedAt.AddHours(1), null);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task RevokeAll_MultipleUsersAndAlreadyRevokedToken_RevokesOnlyActiveTokensOfTargetUser()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(CreatedAt, seedRoles: false);
        var targetUser = Guid.NewGuid();
        var otherUser = Guid.NewGuid();
        var earlierRevokedAt = CreatedAt.AddMinutes(30);
        var revokeAllAt = CreatedAt.AddHours(4);

        var targetActiveHash1 = RefreshTokenHash.Compute("target-active-1");
        var targetActiveHash2 = RefreshTokenHash.Compute("target-active-2");
        var targetRevokedHash = RefreshTokenHash.Compute("target-revoked");
        var otherActiveHash = RefreshTokenHash.Compute("other-active");

        await host.RefreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), targetUser, targetActiveHash1, CreatedAt, ExpiresAt, null, null));
        await host.RefreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), targetUser, targetActiveHash2, CreatedAt, ExpiresAt, null, null));
        await host.RefreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), targetUser, targetRevokedHash, CreatedAt, ExpiresAt, earlierRevokedAt, "prior-replacement"));
        await host.RefreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), otherUser, otherActiveHash, CreatedAt, ExpiresAt, null, null));
        await host.UnitOfWork.SaveChangesAsync();

        await host.RefreshTokenStore.RevokeAllAsync(targetUser, revokeAllAt);
        await host.UnitOfWork.SaveChangesAsync();

        using var readScope = host.CreateScope();
        var reader = readScope.ServiceProvider.GetRequiredService<IRefreshTokenStore>();
        (await reader.FindByHashAsync(targetActiveHash1))!.RevokedAtUtc.Should().Be(revokeAllAt);
        (await reader.FindByHashAsync(targetActiveHash2))!.RevokedAtUtc.Should().Be(revokeAllAt);
        var alreadyRevoked = await reader.FindByHashAsync(targetRevokedHash);
        alreadyRevoked!.RevokedAtUtc.Should().Be(earlierRevokedAt);
        alreadyRevoked.ReplacedByHash.Should().Be("prior-replacement");
        (await reader.FindByHashAsync(otherActiveHash))!.RevokedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task AddAsync_WithoutSaveChanges_DoesNotPersistToDatabase()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(CreatedAt, seedRoles: false);
        var hash = RefreshTokenHash.Compute("unsaved-token");

        await host.RefreshTokenStore.AddAsync(new RefreshTokenRecord(Guid.NewGuid(), Guid.NewGuid(), hash, CreatedAt, ExpiresAt, null, null));

        using var readScope = host.CreateScope();
        var reader = readScope.ServiceProvider.GetRequiredService<IRefreshTokenStore>();
        (await reader.FindByHashAsync(hash)).Should().BeNull();
    }

    [Fact]
    public async Task AuthHandlers_WithRealSqliteStores_CompletesRegisterLoginRefreshAndLogout()
    {
        await using var host = await AuthSqliteTestHost.CreateAsync(CreatedAt, seedRoles: true);
        var register = host.Services.GetRequiredService<RegisterCommandHandler>();
        var login = host.Services.GetRequiredService<LoginCommandHandler>();
        var refresh = host.Services.GetRequiredService<RefreshCommandHandler>();
        var logout = host.Services.GetRequiredService<LogoutCommandHandler>();
        var password = AuthSqliteTestHost.NewPassword();

        var user = await register.HandleAsync(new RegisterCommand("flow@example.com", password, "Flow Student"));
        user.Role.Should().Be(Roles.Student);

        var session = await login.HandleAsync(new LoginCommand("flow@example.com", password));
        session.Should().NotBeNull();

        var rotated = await refresh.HandleAsync(new RefreshCommand(session!.RefreshToken));
        rotated.Should().NotBeNull();
        rotated!.RefreshToken.Should().NotBe(session.RefreshToken);

        await logout.HandleAsync(new LogoutCommand(rotated.RefreshToken));

        using var verifyScope = host.CreateScope();
        var tokens = await verifyScope.ServiceProvider.GetRequiredService<LabDesk.Infrastructure.Persistence.AppDbContext>()
            .RefreshTokens.AsNoTracking().ToListAsync();
        tokens.Should().HaveCount(2);
        tokens.Should().OnlyContain(token => token.RevokedAtUtc != null);
    }
}
