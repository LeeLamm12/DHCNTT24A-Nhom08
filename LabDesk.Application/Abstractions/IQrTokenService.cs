namespace LabDesk.Application.Abstractions;

public interface IQrTokenService
{
    string Generate(Guid machineId, int version);

    bool TryValidate(
        string token,
        out Guid machineId,
        out int version);
}