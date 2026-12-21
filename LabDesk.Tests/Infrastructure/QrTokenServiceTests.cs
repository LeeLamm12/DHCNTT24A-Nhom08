using Xunit;
using Microsoft.Extensions.Configuration;
using LabDesk.Infrastructure.Auth;

namespace LabDesk.Tests.Infrastructure;

public class QrTokenServiceTests
{
    private static QrTokenService CreateService()
    {
        var settings = new Dictionary<string, string?>
        {
            ["QrSettings:Secret"] =
                "LabDesk-Unit-Test-Secret-Only"
        };

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        return new QrTokenService(config);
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

        var settings = new Dictionary<string, string?>
        {
            ["QrSettings:Secret"] = "Different-Test-Secret"
        };

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var otherService = new QrTokenService(config);

        var result = otherService.TryValidate(
            token, out _, out _);

        Assert.False(result);
    }
}