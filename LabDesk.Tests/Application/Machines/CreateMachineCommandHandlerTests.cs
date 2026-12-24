using FluentAssertions;
using LabDesk.Application.Common;
using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Handlers;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using Moq;

namespace LabDesk.Tests.Application.Machines;

public sealed class CreateMachineCommandHandlerTests
{
    private readonly Mock<IMachineRepository> _machines = new();
    private readonly Mock<ILabRepository> _labs = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Lab _lab = Lab.Create("Lab A", "Floor 2");
    private readonly CreateMachineCommandHandler _handler;

    public CreateMachineCommandHandlerTests()
    {
        _labs.Setup(x => x.GetByIdAsync(_lab.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_lab);
        _handler = new CreateMachineCommandHandler(_machines.Object, _labs.Object, _unitOfWork.Object);
    }

    [Theory]
    [InlineData("PC-01")]
    [InlineData("  PC-01\t")]
    public async Task HandleAsync_ValidCode_AddsNormalizedMachineAndSavesOnceWithToken(string code)
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        _machines.Setup(x => x.GetByCodeAsync("PC-01", ct)).ReturnsAsync((Machine?)null);
        _unitOfWork.Setup(x => x.SaveChangesAsync(ct)).ReturnsAsync(1);

        var result = await _handler.HandleAsync(new CreateMachineCommand(code, _lab.Id), ct);

        result.Id.Should().NotBeEmpty();
        result.Code.Should().Be("PC-01");
        result.LabId.Should().Be(_lab.Id);
        result.Status.Should().Be(MachineStatus.Active);
        result.QrVersion.Should().Be(1);
        _labs.Verify(x => x.GetByIdAsync(_lab.Id, ct), Times.Once);
        _machines.Verify(x => x.GetByCodeAsync("PC-01", ct), Times.Once);
        _machines.Verify(x => x.Add(It.Is<Machine>(m =>
            m.Id == result.Id && m.Code == "PC-01" && m.LabId == _lab.Id)), Times.Once);
        _unitOfWork.Verify(x => x.SaveChangesAsync(ct), Times.Once);
        _machines.VerifyNoOtherCalls();
        _unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_DuplicateCodeAfterTrim_ThrowsConflictWithoutWriting()
    {
        _machines.Setup(x => x.GetByCodeAsync("PC-01", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Machine.Create("PC-01", _lab.Id));

        var act = () => _handler.HandleAsync(new CreateMachineCommand(" PC-01 ", _lab.Id));

        await act.Should().ThrowAsync<ConflictException>();
        VerifyNoWrites();
    }

    [Fact]
    public async Task HandleAsync_MissingLab_ThrowsNotFoundWithoutCheckingCodeOrWriting()
    {
        var command = new CreateMachineCommand("PC-01", Guid.NewGuid());
        _labs.Setup(x => x.GetByIdAsync(command.LabId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Lab?)null);

        var act = () => _handler.HandleAsync(command);

        await act.Should().ThrowAsync<NotFoundException>();
        _machines.Verify(x => x.GetByCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoWrites();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData("1234567890123456789012345678901", false)]
    [InlineData("PC-01", true)]
    public async Task HandleAsync_InvalidInput_ThrowsBeforeRepositoryAccess(string? code, bool emptyLabId)
    {
        var command = new CreateMachineCommand(code!, emptyLabId ? Guid.Empty : _lab.Id);

        var act = () => _handler.HandleAsync(command);

        await act.Should().ThrowAsync<ArgumentException>();
        _labs.VerifyNoOtherCalls();
        _machines.VerifyNoOtherCalls();
        VerifyNoWrites();
    }

    private void VerifyNoWrites()
    {
        _machines.Verify(x => x.Add(It.IsAny<Machine>()), Times.Never);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
