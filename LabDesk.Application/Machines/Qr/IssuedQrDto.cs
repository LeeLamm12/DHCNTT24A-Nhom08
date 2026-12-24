namespace LabDesk.Application.Machines.Qr;

public sealed record IssuedQrDto(string Token, int Version, string ReportUrl);
