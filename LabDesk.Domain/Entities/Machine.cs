using LabDesk.Domain.Enums;

namespace LabDesk.Domain.Entities;

public class Machine
{
    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public Guid LabId { get; private set; }

    public MachineStatus Status { get; private set; }

    public int QrVersion { get; private set; }

    private Machine()
    {
    }

    public static Machine Create(string code, Guid labId)
    {
        return new Machine
        {
            Id = Guid.NewGuid(),
            Code = NormalizeCode(code),
            LabId = labId,
            Status = MachineStatus.Active,
            QrVersion = 1
        };
    }

    public void Update(string code, Guid labId)
    {
        if (labId == Guid.Empty)
            throw new ArgumentException("ID cannot be empty.", nameof(labId));

        Code = NormalizeCode(code);
        LabId = labId;
    }

    private static string NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Machine code is required.");

        code = code.Trim();

        if (code.Length > 30)
            throw new ArgumentException("Machine code is too long.");

        return code;
    }

    public void Retire()
    {
        Status = MachineStatus.Retired;
    }

    public int RotateQr()
    {
        QrVersion++;
        return QrVersion;
    }

    public bool CanReceiveTicket()
    {
        return Status == MachineStatus.Active;
    }
}
