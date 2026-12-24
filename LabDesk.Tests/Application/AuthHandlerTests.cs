using FluentAssertions;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Auth;
using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;
using LabDesk.Tests.Support;
using Moq;

namespace LabDesk.Tests.Application;

public sealed class AuthHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Login_WrongPassword_ReturnsNull()
    {
        var identity = new Mock<IIdentityService>();
        var jwt = new Mock<IJwtTokenService>();
        var store = new Mock<IRefreshTokenStore>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var user = new AuthUser(Guid.NewGuid(), "student@example.com", "Student");
        identity.Setup(x => x.FindByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        identity.Setup(x => x.CheckPasswordAsync(user.Id, "wrong", It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var handler = new LoginCommandHandler(identity.Object, jwt.Object, store.Object, unitOfWork.Object, CreateClock());

        var result = await handler.HandleAsync(new LoginCommand(user.Email, "wrong"));

        result.Should().BeNull();
        jwt.Verify(x => x.CreateAccessToken(It.IsAny<AuthUser>()), Times.Never);
        store.Verify(x => x.AddAsync(It.IsAny<RefreshTokenRecord>(), It.IsAny<CancellationToken>()), Times.Never);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Login_UnknownEmail_ReturnsNull()
    {
        var identity = new Mock<IIdentityService>();
        var jwt = new Mock<IJwtTokenService>();
        var store = new Mock<IRefreshTokenStore>();
        var unitOfWork = new Mock<IUnitOfWork>();
        identity.Setup(x => x.FindByEmailAsync("unknown@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuthUser?)null);
        var handler = new LoginCommandHandler(identity.Object, jwt.Object, store.Object, unitOfWork.Object, CreateClock());

        var result = await handler.HandleAsync(new LoginCommand("unknown@example.com", "password"));

        result.Should().BeNull();
        identity.Verify(x => x.CheckPasswordAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        jwt.Verify(x => x.CreateAccessToken(It.IsAny<AuthUser>()), Times.Never);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Refresh_RotatesToken()
    {
        const string oldToken = "old-refresh-token";
        var identity = new Mock<IIdentityService>();
        var jwt = new Mock<IJwtTokenService>();
        var store = new Mock<IRefreshTokenStore>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var userId = Guid.NewGuid();
        var user = new AuthUser(userId, "tech@example.com", "Student");
        var oldHash = RefreshTokenHash.Compute(oldToken);
        var oldRecord = new RefreshTokenRecord(Guid.NewGuid(), userId, oldHash, Now.AddDays(-1), Now.AddDays(6), null, null);
        string? replacementHash = null;
        store.Setup(x => x.FindByHashAsync(oldHash, It.IsAny<CancellationToken>())).ReturnsAsync(oldRecord);
        store.Setup(x => x.RevokeAsync(oldHash, Now, It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback<string, DateTime, string?, CancellationToken>((_, _, hash, _) => replacementHash = hash)
            .Returns(Task.CompletedTask);
        store.Setup(x => x.AddAsync(It.IsAny<RefreshTokenRecord>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        identity.Setup(x => x.FindByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        identity.Setup(x => x.GetRoleAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync("Technician");
        jwt.Setup(x => x.CreateAccessToken(It.IsAny<AuthUser>())).Returns("new-access-token");
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var handler = new RefreshCommandHandler(identity.Object, jwt.Object, store.Object, unitOfWork.Object, CreateClock());

        var result = await handler.HandleAsync(new RefreshCommand(oldToken));

        result.Should().NotBeNull();
        result!.AccessToken.Should().Be("new-access-token");
        result.RefreshToken.Should().NotBe(oldToken);
        result.RefreshExpiresAtUtc.Should().Be(Now.AddDays(7));
        replacementHash.Should().Be(RefreshTokenHash.Compute(result.RefreshToken));
        store.Verify(x => x.RevokeAsync(oldHash, Now, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
        store.Verify(x => x.AddAsync(It.Is<RefreshTokenRecord>(token =>
            token.UserId == userId && token.TokenHash == replacementHash && token.ExpiresAtUtc == Now.AddDays(7)),
            It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Refresh_WithRevokedToken_RevokesAllAndFails()
    {
        const string oldToken = "revoked-refresh-token";
        var identity = new Mock<IIdentityService>();
        var jwt = new Mock<IJwtTokenService>();
        var store = new Mock<IRefreshTokenStore>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var userId = Guid.NewGuid();
        var tokenHash = RefreshTokenHash.Compute(oldToken);
        var token = new RefreshTokenRecord(Guid.NewGuid(), userId, tokenHash, Now.AddDays(-2), Now.AddDays(5), Now.AddDays(-1), "replacement-hash");
        store.Setup(x => x.FindByHashAsync(tokenHash, It.IsAny<CancellationToken>())).ReturnsAsync(token);
        store.Setup(x => x.RevokeAllAsync(userId, Now, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var handler = new RefreshCommandHandler(identity.Object, jwt.Object, store.Object, unitOfWork.Object, CreateClock());

        var result = await handler.HandleAsync(new RefreshCommand(oldToken));

        result.Should().BeNull();
        store.Verify(x => x.RevokeAllAsync(userId, Now, It.IsAny<CancellationToken>()), Times.Once);
        store.Verify(x => x.AddAsync(It.IsAny<RefreshTokenRecord>(), It.IsAny<CancellationToken>()), Times.Never);
        jwt.Verify(x => x.CreateAccessToken(It.IsAny<AuthUser>()), Times.Never);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ThrowsConflictAndNeverSaves()
    {
        var identity = new Mock<IIdentityService>();
        identity.Setup(x => x.EmailExistsAsync("student@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new RegisterCommandHandler(identity.Object);

        var act = () => handler.HandleAsync(new RegisterCommand("student@example.com", "Password123", "Student Name"));

        await act.Should().ThrowAsync<ConflictException>();
        identity.Verify(x => x.CreateUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ManualClock CreateClock() => new(new DateTimeOffset(Now));
}
