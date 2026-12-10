using Xunit;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Tests.Domain;

public class MachineTests
{
    [Fact]
    public void Create_WithValidData_SetsFields()
    {
        var labId = Guid.NewGuid();

        var machine = Machine.Create("P201-M05", labId);

        Assert.NotEqual(Guid.Empty, machine.Id);
        Assert.Equal("P201-M05", machine.Code);
        Assert.Equal(labId, machine.LabId);
        Assert.Equal(MachineStatus.Active, machine.Status);
        Assert.Equal(1, machine.QrVersion);
    }

    [Fact]
    public void Create_WithEmptyCode_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            Machine.Create("", Guid.NewGuid()));
    }

    [Fact]
    public void Create_CodeTooLong_ThrowsArgumentException()
    {
        var code = new string('A', 31);

        Assert.Throws<ArgumentException>(() =>
            Machine.Create(code, Guid.NewGuid()));
    }

    [Fact]
    public void Retire_CannotReceiveTicket()
    {
        var machine = Machine.Create(
            "P201-M05", Guid.NewGuid());

        machine.Retire();

        Assert.Equal(MachineStatus.Retired, machine.Status);
        Assert.False(machine.CanReceiveTicket());
    }

    [Fact]
    public void RotateQr_IncreasesVersion()
    {
        var machine = Machine.Create(
            "P201-M05", Guid.NewGuid());

        var version = machine.RotateQr();

        Assert.Equal(2, version);
        Assert.Equal(2, machine.QrVersion);
    }

    [Fact]
    public void ActiveMachine_CanReceiveTicket()
    {
        var machine = Machine.Create(
            "P201-M05", Guid.NewGuid());

        Assert.True(machine.CanReceiveTicket());
    }
}