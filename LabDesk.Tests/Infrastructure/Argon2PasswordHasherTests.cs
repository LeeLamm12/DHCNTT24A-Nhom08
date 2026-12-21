using LabDesk.Infrastructure.Auth;
using LabDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace LabDesk.Tests.Infrastructure;

public sealed class Argon2PasswordHasherTests
{
    private readonly Argon2PasswordHasher _hasher = new();
    private readonly AppUser _user = new() { FullName = "Test User" };

    [Fact]
    public void HashPassword_ThenVerify_Succeeds()
    {
        const string password = "StrongPassword123";

        var hashedPassword = _hasher.HashPassword(_user, password);
        var result = _hasher.VerifyHashedPassword(_user, hashedPassword, password);

        Assert.StartsWith("$argon2id$v=19$m=65536,t=4,p=2$", hashedPassword);
        Assert.Equal(PasswordVerificationResult.Success, result);
    }

    [Fact]
    public void VerifyHashedPassword_WithWrongPassword_Fails()
    {
        var hashedPassword = _hasher.HashPassword(_user, "StrongPassword123");

        var result = _hasher.VerifyHashedPassword(_user, hashedPassword, "WrongPassword123");

        Assert.Equal(PasswordVerificationResult.Failed, result);
    }

    [Fact]
    public void VerifyHashedPassword_WithMalformedHash_FailsWithoutThrowing()
    {
        var result = _hasher.VerifyHashedPassword(_user, "not-an-argon2-hash", "StrongPassword123");

        Assert.Equal(PasswordVerificationResult.Failed, result);
    }
}
