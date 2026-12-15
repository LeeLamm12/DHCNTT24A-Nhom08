using LabDesk.Application.Machines.Validators;

namespace LabDesk.Tests.Application.Machines;

public class MachineIdValidatorTests
{
    [Fact]
    public void Validate_ValidMachineId_DoesNotThrow()
    {
        MachineIdValidator.Validate(Guid.NewGuid());
    }

    [Fact]
    public void Validate_EmptyMachineId_ThrowsArgumentException()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            MachineIdValidator.Validate(Guid.Empty));

        Assert.Equal("machineId", error.ParamName);
    }
}
