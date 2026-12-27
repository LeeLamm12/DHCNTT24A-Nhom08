using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Application.Machines.Qr;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Moq;

namespace LabDesk.Tests.Application.Machines.Qr;

public class ResolveMachineQrQueryHandlerTests
{
    private readonly Mock<IQrTokenService> _tokens = new(MockBehavior.Strict);
    private readonly Mock<IMachineRepository> _machines = new(MockBehavior.Strict);
    private readonly Mock<ILabRepository> _labs = new(MockBehavior.Strict);
    private readonly VerifyQrQuery _query = new("test-token");
    private readonly Lab _lab = Lab.Create("Lab A", null);
    private readonly Machine _machine;
    private readonly ResolveMachineQrQueryHandler _handler;

    public ResolveMachineQrQueryHandlerTests()
    {
        _machine = Machine.Create("PC-08", _lab.Id);
        _handler = new(new QrMachineResolver(_tokens.Object, _machines.Object), _labs.Object);
    }

    private void SetupToken(int version, bool valid = true)
    {
        var id = _machine.Id;
        _tokens.Setup(t => t.TryValidate(_query.Token, out id, out version)).Returns(valid);
    }

    [Fact]
    public async Task HandleAsync_ValidToken_ReturnsEntityValuesAndForwardsCancellationToken()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        _machine.Retire();
        var version = _machine.QrVersion;
        SetupToken(version);
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, ct)).ReturnsAsync(_machine);
        _labs.Setup(l => l.GetByIdAsync(_machine.LabId, ct)).ReturnsAsync(_lab);
        var expected = new VerifiedQrDto(_machine.Id, _machine.Code, _lab.Id, _lab.Name, _machine.Status);

        var actual = await _handler.HandleAsync(_query, ct);

        Assert.Equal(expected, actual);
        Assert.Equal(version, _machine.QrVersion);
        _machines.Verify(m => m.GetByIdAsync(_machine.Id, ct), Times.Once);
        _labs.Verify(l => l.GetByIdAsync(_machine.LabId, ct), Times.Once);
        _machines.VerifyNoOtherCalls();
        _labs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_InvalidToken_ThrowsBusinessRuleExceptionAndSkipsRepositories()
    {
        SetupToken(0, valid: false);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _handler.HandleAsync(_query));

        _machines.VerifyNoOtherCalls();
        _labs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_VersionMismatch_ThrowsBusinessRuleExceptionAndSkipsLab()
    {
        SetupToken(_machine.QrVersion + 1);
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, default)).ReturnsAsync(_machine);

        await Assert.ThrowsAsync<BusinessRuleException>(() => _handler.HandleAsync(_query));

        _machines.Verify(m => m.GetByIdAsync(_machine.Id, default), Times.Once);
        _labs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_MissingMachine_ThrowsNotFoundExceptionAndSkipsLab()
    {
        SetupToken(_machine.QrVersion);
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, default)).ReturnsAsync((Machine?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _handler.HandleAsync(_query));

        _machines.Verify(m => m.GetByIdAsync(_machine.Id, default), Times.Once);
        _labs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_MissingLab_ThrowsNotFoundException()
    {
        SetupToken(_machine.QrVersion);
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, default)).ReturnsAsync(_machine);
        _labs.Setup(l => l.GetByIdAsync(_machine.LabId, default)).ReturnsAsync((Lab?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _handler.HandleAsync(_query));

        _labs.Verify(l => l.GetByIdAsync(_machine.LabId, default), Times.Once);
    }
}
