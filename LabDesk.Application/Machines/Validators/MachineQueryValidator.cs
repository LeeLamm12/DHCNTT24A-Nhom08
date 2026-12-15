using LabDesk.Application.Machines.Queries;

namespace LabDesk.Application.Machines.Validators;

public static class MachineQueryValidator
{
    public static void Validate(GetMachineByCodeQuery query) =>
        CreateMachineCommandValidator.ValidateCode(query.Code);

    public static void Validate(GetMachineByIdQuery query) =>
        MachineIdValidator.Validate(query.MachineId);

    public static void Validate(ListMachinesByLabQuery query) =>
        MachineIdValidator.ValidateLabId(query.LabId);
}
