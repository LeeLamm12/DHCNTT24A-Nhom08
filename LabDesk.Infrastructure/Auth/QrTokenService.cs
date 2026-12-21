using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LabDesk.Application.Abstractions;
using Microsoft.Extensions.Configuration;

namespace LabDesk.Infrastructure.Auth;

public class QrTokenService(IConfiguration config)
    : IQrTokenService
{
    private record Body(Guid MachineId, int Version);

    public string Generate(Guid machineId, int version)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(
            new Body(machineId, version));

        var body = Base64Url.EncodeToString(json);

        var signature = Base64Url.EncodeToString(
            Sign(body));

        return $"{body}.{signature}";
    }

    public bool TryValidate(
        string token,
        out Guid machineId,
        out int version)
    {
        machineId = Guid.Empty;
        version = 0;

        if (string.IsNullOrWhiteSpace(token))
            return false;

        var parts = token.Split('.');

        if (parts.Length != 2)
            return false;

        try
        {
            var signature =
                Base64Url.DecodeFromChars(parts[1]);

            var expectedSignature = Sign(parts[0]);

            if (!CryptographicOperations.FixedTimeEquals(
                    expectedSignature, signature))
                return false;

            var body = JsonSerializer.Deserialize<Body>(
                Base64Url.DecodeFromChars(parts[0]));

            if (body is null ||
                body.MachineId == Guid.Empty ||
                body.Version < 1)
                return false;

            machineId = body.MachineId;
            version = body.Version;

            return true;
        }
        catch (Exception ex)
            when (ex is FormatException or JsonException)
        {
            return false;
        }
    }

    private byte[] Sign(string data)
    {
        var secret = config[QrSettings.SecretKey];

        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException(
                "Missing QrSettings:Secret.");

        var key = Encoding.UTF8.GetBytes(secret);
        if (key.Length < QrSettings.MinimumSecretBytes)
            throw new InvalidOperationException(
                $"{QrSettings.SecretKey} must be at least {QrSettings.MinimumSecretBytes} UTF-8 bytes.");

        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(data));
    }
}
