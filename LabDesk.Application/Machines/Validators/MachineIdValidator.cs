namespace LabDesk.Application.Machines.Validators;

public static class MachineIdValidator
{
    public static void Validate(Guid machineId) => ValidateId(machineId, nameof(machineId));

    internal static void ValidateLabId(Guid labId) => ValidateId(labId, nameof(labId));

    private static void ValidateId(Guid id, string parameterName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("ID cannot be empty.", parameterName);
    }
}
