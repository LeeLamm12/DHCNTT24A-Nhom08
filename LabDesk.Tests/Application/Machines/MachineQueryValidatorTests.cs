using LabDesk.Application.Machines.Queries;
using LabDesk.Application.Machines.Validators;

namespace LabDesk.Tests.Application.Machines;

public class MachineQueryValidatorTests
{
    [Fact]
    public void Validate_NullCode_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            MachineQueryValidator.Validate(new GetMachineByCodeQuery(null!)));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_EmptyCode_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            MachineQueryValidator.Validate(new GetMachineByCodeQuery("")));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_WhitespaceCode_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            MachineQueryValidator.Validate(new GetMachineByCodeQuery(" \t ")));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_CodeOver30AfterTrim_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            MachineQueryValidator.Validate(new GetMachineByCodeQuery(" " + new string('A', 31) + " ")));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_CodeAtLimitAfterTrim_DoesNotThrow()
    {
        MachineQueryValidator.Validate(new GetMachineByCodeQuery(" " + new string('A', 30) + " "));
    }

    [Fact]
    public void Validate_EmptyMachineId_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            MachineQueryValidator.Validate(new GetMachineByIdQuery(Guid.Empty)));

        Assert.Equal("machineId", error.ParamName);
    }

    [Fact]
    public void Validate_EmptyLabId_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            MachineQueryValidator.Validate(new ListMachinesByLabQuery(Guid.Empty)));

        Assert.Equal("labId", error.ParamName);
    }
}
