using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using LabDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace LabDesk.Infrastructure.Auth;

public sealed class Argon2PasswordHasher : IPasswordHasher<AppUser>
{
    private const int MemorySizeKiB = 65_536;
    private const int Iterations = 4;
    private const int DegreeOfParallelism = 2;
    private const int SaltSizeBytes = 16;
    private const int HashSizeBytes = 32;
    private const string ParameterSegment = "m=65536,t=4,p=2";

    public string HashPassword(AppUser user, string password)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = DeriveHash(password, salt);
        try
        {
            return $"$argon2id$v=19${ParameterSegment}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
            CryptographicOperations.ZeroMemory(salt);
        }
    }

    public PasswordVerificationResult VerifyHashedPassword(AppUser user, string hashedPassword, string providedPassword)
    {
        if (user is null || string.IsNullOrWhiteSpace(hashedPassword) || providedPassword is null ||
            !TryParse(hashedPassword, out var salt, out var expectedHash))
        {
            return PasswordVerificationResult.Failed;
        }

        try
        {
            var actualHash = DeriveHash(providedPassword, salt);
            try
            {
                return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash)
                    ? PasswordVerificationResult.Success
                    : PasswordVerificationResult.Failed;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(actualHash);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(salt);
            CryptographicOperations.ZeroMemory(expectedHash);
        }
    }

    private static byte[] DeriveHash(string password, byte[] salt)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        try
        {
            using var argon2 = new Argon2id(passwordBytes)
            {
                Salt = salt,
                MemorySize = MemorySizeKiB,
                Iterations = Iterations,
                DegreeOfParallelism = DegreeOfParallelism
            };

            return argon2.GetBytesAsync(HashSizeBytes).GetAwaiter().GetResult();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
        }
    }

    private static bool TryParse(string encoded, out byte[] salt, out byte[] hash)
    {
        salt = [];
        hash = [];
        var parts = encoded.Split('$');
        if (parts.Length != 6 || parts[0].Length != 0 || parts[1] != "argon2id" ||
            parts[2] != "v=19" || parts[3] != ParameterSegment)
        {
            return false;
        }

        try
        {
            salt = Convert.FromBase64String(parts[4]);
            hash = Convert.FromBase64String(parts[5]);
            if (salt.Length == SaltSizeBytes && hash.Length == HashSizeBytes)
            {
                return true;
            }

            CryptographicOperations.ZeroMemory(salt);
            CryptographicOperations.ZeroMemory(hash);
            salt = [];
            hash = [];
            return false;
        }
        catch (FormatException)
        {
            CryptographicOperations.ZeroMemory(salt);
            CryptographicOperations.ZeroMemory(hash);
            salt = [];
            hash = [];
            return false;
        }
    }
}
