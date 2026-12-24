namespace LabDesk.Application.Machines.Qr;

public static class IssueQrCommandValidator
{
    public static bool IsValid(IssueQrCommand command) =>
        command.MachineId != Guid.Empty;
}
