using LabDesk.Application.Machines.Mappings;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;

namespace LabDesk.Tests.Application.Machines;

public class MachineMapperTests
{
    [Fact]
    public void ToDto_MapsAllFields()
    {
        var machine = Machine.Create("P201-M01", Guid.NewGuid());

        var dto = machine.ToDto();

        Assert.Equal(machine.Id, dto.Id);
        Assert.Equal(machine.Code, dto.Code);
        Assert.Equal(machine.LabId, dto.LabId);
        Assert.Equal(machine.Status, dto.Status);
        Assert.Equal(machine.QrVersion, dto.QrVersion);
    }

    [Fact]
    public void ToDto_AfterRetire_MapsRetiredStatus()
    {
        var machine = Machine.Create("P201-M01", Guid.NewGuid());
        machine.Retire();

        Assert.Equal(MachineStatus.Retired, machine.ToDto().Status);
    }

    [Fact]
    public void ToDto_AfterRotateQr_MapsUpdatedVersion()
    {
        var machine = Machine.Create("P201-M01", Guid.NewGuid());
        var version = machine.RotateQr();

        Assert.Equal(version, machine.ToDto().QrVersion);
    }

    [Fact]
    public void ToDtoList_EmptyInput_ReturnsEmptyList()
    {
        Assert.Empty(Array.Empty<Machine>().ToDtoList());
    }

    [Fact]
    public void ToDtoList_MultipleMachines_MapsEachInOrder()
    {
        var first = Machine.Create("P201-M02", Guid.NewGuid());
        var second = Machine.Create("P101-M01", Guid.NewGuid());
        first.RotateQr();
        second.Retire();

        var dtos = new[] { first, second }.ToDtoList();

        Assert.Collection(dtos,
            dto => Assert.Equal(first.ToDto(), dto),
            dto => Assert.Equal(second.ToDto(), dto));
    }
}
