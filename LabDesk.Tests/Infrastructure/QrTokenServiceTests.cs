using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using Xunit;
using Microsoft.Extensions.Configuration;
using LabDesk.Infrastructure.Auth;

namespace LabDesk.Tests.Infrastructure;

public class QrTokenServiceTests
{
    private static QrTokenService CreateService(string? secret = "LabDesk-Unit-Test-Secret-Only-QR")
    {
        var settings = new Dictionary<string, string?>();
        if (secret is not null)
            settings[QrSettings.SecretKey] = secret;

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        return new QrTokenService(config);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("                                ")]
    public void MissingOrBlankSecret_Throws(string? secret)
    {
        AssertInvalidSecret(secret);
    }

    [Fact]
    public void SecretOf31Bytes_Throws()
    {
        AssertInvalidSecret(new string('a', 31));
    }

    private static void AssertInvalidSecret(string? secret)
    {
        var token = CreateService().Generate(Guid.NewGuid(), 1);
        var service = CreateService(secret);

        Assert.Throws<InvalidOperationException>(() => service.Generate(Guid.NewGuid(), 1));
        Assert.Throws<InvalidOperationException>(() => service.TryValidate(token, out _, out _));
    }

    [Theory]
    [InlineData('a', 32)]
    [InlineData('é', 16)]
    public void SecretOf32Utf8Bytes_AllowsRoundTrip(char character, int count)
    {
        var secret = new string(character, count);
        Assert.Equal(32, Encoding.UTF8.GetByteCount(secret));
        var service = CreateService(secret);
        var token = service.Generate(Guid.NewGuid(), 1);

        Assert.True(service.TryValidate(token, out _, out _));
    }

    [Fact]
    public void Generate_ValidToken_ReturnsCorrectData()
    {
        var service = CreateService();
        var machineId = Guid.NewGuid();
        var version = 1;

        var token = service.Generate(machineId, version);

        var result = service.TryValidate(
            token,
            out var actualMachineId,
            out var actualVersion);

        Assert.True(result);
        Assert.Equal(machineId, actualMachineId);
        Assert.Equal(version, actualVersion);
    }

    [Fact]
    public void TryValidate_ChangedJsonPayloadWithOriginalSignature_ReturnsFalse()
    {
        var service = CreateService();
        var machineId = Guid.NewGuid();
        var token = service.Generate(machineId, 1);
        Assert.True(service.TryValidate(token, out _, out _));

        var signature = token.Split('.')[1];
        var json = JsonSerializer.SerializeToUtf8Bytes(new { MachineId = machineId, Version = 2 });
        var tamperedToken = $"{Base64Url.EncodeToString(json)}.{signature}";

        Assert.False(service.TryValidate(tamperedToken, out _, out _));
    }

    [Fact]
    public void TryValidate_TamperedToken_ReturnsFalse()
    {
        var service = CreateService();

        var token = service.Generate(Guid.NewGuid(), 1);

        var parts = token.Split('.');

        var signature = parts[1];

        var firstChar = signature[0] == 'A' ? 'B' : 'A';

        var tamperedToken =
            parts[0] + "." + firstChar + signature[1..];

        var result = service.TryValidate(
            tamperedToken, out _, out _);

        Assert.False(result);
    }

    [Fact]
    public void TryValidate_InvalidFormat_ReturnsFalse()
    {
        var service = CreateService();

        var result = service.TryValidate(
            "invalid-token", out _, out _);

        Assert.False(result);
    }

    [Fact]
    public void TryValidate_EmptyToken_ReturnsFalse()
    {
        var service = CreateService();

        var result = service.TryValidate(
            "", out _, out _);

        Assert.False(result);
    }

    [Fact]
    public void TryValidate_WrongSecret_ReturnsFalse()
    {
        var service = CreateService();

        var token = service.Generate(Guid.NewGuid(), 1);

        var otherService = CreateService(new string('b', 32));

        var result = otherService.TryValidate(
            token, out _, out _);

        Assert.False(result);
    }
}
