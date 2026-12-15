using LabDesk.Application.Machines.Commands;
using LabDesk.Application.Machines.Validators;

namespace LabDesk.Tests.Application.Machines;

public class CreateMachineCommandValidatorTests
{
    [Fact]
    public void Validate_NullCode_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CreateMachineCommandValidator.Validate(new CreateMachineCommand(null!, Guid.NewGuid())));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_EmptyCode_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CreateMachineCommandValidator.Validate(new CreateMachineCommand("", Guid.NewGuid())));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_WhitespaceCode_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CreateMachineCommandValidator.Validate(new CreateMachineCommand(" \t ", Guid.NewGuid())));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_CodeOver30AfterTrim_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CreateMachineCommandValidator.Validate(new CreateMachineCommand(" " + new string('A', 31) + " ", Guid.NewGuid())));

        Assert.Equal("code", error.ParamName);
    }

    [Fact]
    public void Validate_CodeAtLimitAfterTrim_DoesNotThrow()
    {
        CreateMachineCommandValidator.Validate(new CreateMachineCommand(" " + new string('A', 30) + " ", Guid.NewGuid()));
    }

    [Fact]
    public void Validate_ValidCommand_DoesNotThrow()
    {
        CreateMachineCommandValidator.Validate(new CreateMachineCommand("PC-01", Guid.NewGuid()));
    }

    [Fact]
    public void Validate_CodeAtLimit_DoesNotThrow()
    {
        CreateMachineCommandValidator.Validate(new CreateMachineCommand(new string('A', 30), Guid.NewGuid()));
    }

    [Fact]
    public void Validate_EmptyLabId_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CreateMachineCommandValidator.Validate(new CreateMachineCommand("PC-01", Guid.Empty)));

        Assert.Equal("labId", error.ParamName);
    }
}
