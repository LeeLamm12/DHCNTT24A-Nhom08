using FluentAssertions;
using LabDesk.Application.Common;
using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Tests.Support;
using Moq;

namespace LabDesk.Tests.Application.Machines;

public sealed class MachineCommandHandlerTests : IDisposable
{
    private readonly Mock<IMachineRepository> _machines = new();
    private readonly Mock<ILabRepository> _labs = new();
    private readonly Mock<IUnitOfWork> _work = new();
    private readonly Machine _machine = Machine.Create("PC-01", Guid.NewGuid());
    private readonly CancellationTokenSource _source = new();
    private CancellationToken Token => _source.Token;

    public void Dispose() => _source.Dispose();
    private readonly UpdateMachineCommandHandler _update;
    private readonly RetireMachineCommandHandler _retire;
    private readonly DeleteMachineCommandHandler _delete;

    public MachineCommandHandlerTests()
    {
        _machines.Setup(x => x.GetByIdAsync(_machine.Id, Token)).ReturnsAsync(_machine);
        _update = new(_machines.Object, _labs.Object, _work.Object);
        _retire = new(_machines.Object, _work.Object);
        _delete = new(_machines.Object, _work.Object);
    }

    [Fact]
    public async Task Update_ChangesCodeAndLabInPlace_PreservesIdentityStatusAndQr()
    {
        var lab = Lab.Create("Lab B", "Floor 2");
        _machine.Retire();
        _machine.RotateQr();
        var expected = _machine.ToDto() with { Code = "PC-02", LabId = lab.Id };
        _labs.Setup(x => x.GetByIdAsync(lab.Id, Token)).ReturnsAsync(lab);

        var result = await _update.HandleAsync(new(_machine.Id, " PC-02 ", lab.Id), Token);

        result.Should().Be(expected);
        _machine.ToDto().Should().Be(expected);
        _labs.Verify(x => x.GetByIdAsync(lab.Id, Token), Times.Once);
        _machines.Verify(x => x.GetByCodeAsync("PC-02", Token), Times.Once);
        VerifySavedOnce();
    }

    [Fact]
    public async Task Update_OwnCode_AllowsMovingToExistingLab()
    {
        var machines = new InMemoryMachineRepository();
        var labs = new InMemoryLabRepository();
        var lab = Lab.Create("Lab B", "Floor 2");
        labs.Add(lab);
        var handler = new UpdateMachineCommandHandler(machines, labs, _work.Object);

        var result = await handler.HandleAsync(new(machines.DefaultMachineId, " PC-01 ", lab.Id), Token);

        result.Id.Should().Be(machines.DefaultMachineId);
        result.Code.Should().Be("PC-01");
        result.LabId.Should().Be(lab.Id);
        (await machines.ListByLabAsync(lab.Id)).Should().ContainSingle(m => m.Id == result.Id);
        _work.Verify(x => x.SaveChangesAsync(Token), Times.Once);
    }

    [Fact]
    public async Task Update_CodeBelongsToAnotherMachine_ThrowsConflict()
    {
        var before = _machine.ToDto();
        _machines.Setup(x => x.GetByCodeAsync("PC-02", Token))
            .ReturnsAsync(Machine.Create("PC-02", Guid.NewGuid()));

        var act = () => _update.HandleAsync(new(_machine.Id, " PC-02 ", _machine.LabId), Token);

        await act.Should().ThrowAsync<ConflictException>();
        _machine.ToDto().Should().Be(before);
        VerifyNoWrites();
    }

    [Fact]
    public async Task Update_MissingDestinationLab_LeavesMachineUnchanged()
    {
        var before = _machine.ToDto();
        var labId = Guid.NewGuid();

        var act = () => _update.HandleAsync(new(_machine.Id, "PC-02", labId), Token);

        await act.Should().ThrowAsync<NotFoundException>();
        _labs.Verify(x => x.GetByIdAsync(labId, Token), Times.Once);
        _machine.ToDto().Should().Be(before);
        VerifyNoWrites();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("  ", false)]
    [InlineData("1234567890123456789012345678901", false)]
    [InlineData("PC-02", true)]
    public async Task Update_InvalidInput_RejectsBeforeLookup(string? code, bool emptyLab)
    {
        var command = new UpdateMachineCommand(_machine.Id, code!, emptyLab ? Guid.Empty : _machine.LabId);

        var act = () => _update.HandleAsync(command, Token);

        await act.Should().ThrowAsync<ArgumentException>();
        _machines.VerifyNoOtherCalls();
        _labs.VerifyNoOtherCalls();
        VerifyNoWrites();
    }

    [Fact]
    public async Task Retire_OnlyChangesStatus()
    {
        _machine.RotateQr();
        var expected = _machine.ToDto() with { Status = MachineStatus.Retired };

        var result = await _retire.HandleAsync(new(_machine.Id), Token);

        result.Should().Be(expected);
        _machine.CanReceiveTicket().Should().BeFalse();
        _machines.Verify(x => x.Remove(It.IsAny<Machine>()), Times.Never);
        VerifySavedOnce();
    }

    [Fact]
    public async Task Delete_NoTickets_RemovesMachine()
    {
        _machines.Setup(x => x.HasTicketsAsync(_machine.Id, Token)).ReturnsAsync(false);

        await _delete.HandleAsync(new(_machine.Id), Token);

        _machines.Verify(x => x.HasTicketsAsync(_machine.Id, Token), Times.Once);
        _machines.Verify(x => x.Remove(_machine), Times.Once);
        VerifySavedOnce();
    }

    [Fact]
    public async Task Delete_HasTickets_ThrowsConflictWithoutRemovingOrSaving()
    {
        _machines.Setup(x => x.HasTicketsAsync(_machine.Id, Token)).ReturnsAsync(true);

        var act = () => _delete.HandleAsync(new(_machine.Id), Token);

        await act.Should().ThrowAsync<ConflictException>();
        _machines.Verify(x => x.HasTicketsAsync(_machine.Id, Token), Times.Once);
        VerifyNoWrites();
    }

    [Theory]
    [InlineData("Update")]
    [InlineData("Retire")]
    [InlineData("Delete")]
    public async Task MissingMachine_ThrowsNotFoundWithoutFurtherLookups(string operation)
    {
        var id = Guid.NewGuid();

        var act = () => ExecuteAsync(operation, id);

        await act.Should().ThrowAsync<NotFoundException>();
        _machines.Verify(x => x.GetByIdAsync(id, Token), Times.Once);
        _machines.VerifyNoOtherCalls();
        _labs.VerifyNoOtherCalls();
        VerifyNoWrites();
    }

    [Theory]
    [InlineData("Update")]
    [InlineData("Retire")]
    [InlineData("Delete")]
    public async Task EmptyMachineId_RejectsBeforeLookup(string operation)
    {
        var id = Guid.Empty;

        var act = () => ExecuteAsync(operation, id);

        await act.Should().ThrowAsync<ArgumentException>();
        _machines.VerifyNoOtherCalls();
        _labs.VerifyNoOtherCalls();
        VerifyNoWrites();
    }

    private Task ExecuteAsync(string operation, Guid id) => operation switch
    {
        "Update" => _update.HandleAsync(new(id, "PC-02", _machine.LabId), Token),
        "Retire" => _retire.HandleAsync(new(id), Token),
        "Delete" => _delete.HandleAsync(new(id), Token),
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };

    private void VerifySavedOnce()
    {
        _machines.Verify(x => x.GetByIdAsync(_machine.Id, Token), Times.Once);
        _machines.VerifyNoOtherCalls();
        _work.Verify(x => x.SaveChangesAsync(Token), Times.Once);
        _work.VerifyNoOtherCalls();
    }

    private void VerifyNoWrites()
    {
        _machines.Verify(x => x.Add(It.IsAny<Machine>()), Times.Never);
        _machines.Verify(x => x.Remove(It.IsAny<Machine>()), Times.Never);
        _work.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
