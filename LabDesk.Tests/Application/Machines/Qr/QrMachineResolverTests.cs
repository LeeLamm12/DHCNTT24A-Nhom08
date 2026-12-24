using LabDesk.Application.Machines.Qr;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using LabDesk.Infrastructure.Auth;
using Microsoft.Extensions.Configuration;
using Moq;

namespace LabDesk.Tests.Application.Machines.Qr;

public class QrMachineResolverTests
{
    private readonly Mock<IMachineRepository> _machines = new(MockBehavior.Strict);
    private readonly QrTokenService _tokens = new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["QrSettings:Secret"] = "LabDesk-Unit-Test-Secret-Only-QR"
        })
        .Build());
    private readonly QrMachineResolver _resolver;

    public QrMachineResolverTests()
    {
        _resolver = new(_tokens, _machines.Object);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ResolveAsync_BlankToken_SkipsRepository(string token)
    {
        await AssertInvalidTokenAsync(token);
    }

    [Fact]
    public async Task ResolveAsync_TamperedSignature_SkipsRepository()
    {
        var token = _tokens.Generate(Guid.NewGuid(), 1);
        var index = token.IndexOf('.') + 1;
        var replacement = token[index] == 'A' ? 'B' : 'A';
        await AssertInvalidTokenAsync(token[..index] + replacement + token[(index + 1)..]);
    }

    private async Task AssertInvalidTokenAsync(string token)
    {
        var result = await _resolver.ResolveAsync(new VerifyQrQuery(token));

        Assert.Equal(QrMachineStatus.InvalidToken, result.Status);
        Assert.Null(result.Machine);
        _machines.Verify(m => m.GetByIdAsync(
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _machines.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ResolveAsync_MissingMachine_ReturnsMachineNotFound()
    {
        var id = Guid.NewGuid();
        var result = await ResolveSignedTokenAsync(id, 1, null);

        Assert.Equal(QrMachineStatus.MachineNotFound, result.Status);
        Assert.Null(result.Machine);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task ResolveAsync_DifferentVersion_ReturnsVersionMismatch(int offset)
    {
        var machine = Machine.Create("PC-01", Guid.NewGuid());
        var version = machine.RotateQr();

        var result = await ResolveSignedTokenAsync(machine.Id, version + offset, machine);

        Assert.Equal(QrMachineStatus.VersionMismatch, result.Status);
        Assert.Null(result.Machine);
        Assert.Equal(version, machine.QrVersion);
    }

    [Fact]
    public async Task ResolveAsync_CurrentVersion_ReturnsUnchangedMachine()
    {
        var machine = Machine.Create("PC-01", Guid.NewGuid());
        var version = machine.QrVersion;

        var result = await ResolveSignedTokenAsync(machine.Id, version, machine);

        Assert.Equal(QrMachineStatus.Success, result.Status);
        Assert.Same(machine, result.Machine);
        Assert.Equal(version, machine.QrVersion);
    }

    private async Task<QrMachineResult> ResolveSignedTokenAsync(
        Guid id, int version, Machine? machine)
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        _machines.Setup(m => m.GetByIdAsync(id, ct)).ReturnsAsync(machine);
        var query = new VerifyQrQuery(_tokens.Generate(id, version));

        var result = await _resolver.ResolveAsync(query, ct);

        _machines.Verify(m => m.GetByIdAsync(id, ct), Times.Once);
        _machines.VerifyNoOtherCalls();
        return result;
    }
}
