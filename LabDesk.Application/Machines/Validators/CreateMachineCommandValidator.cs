using LabDesk.Application.Machines.Commands;

namespace LabDesk.Application.Machines.Validators;

public static class CreateMachineCommandValidator
{
    public static void Validate(CreateMachineCommand command)
    {
        ValidateCode(command.Code);
        MachineIdValidator.ValidateLabId(command.LabId);
    }

    internal static void ValidateCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Machine code is required.", nameof(code));

        if (code.Trim().Length > 30)
            throw new ArgumentException("Machine code is too long.", nameof(code));
    }
}
