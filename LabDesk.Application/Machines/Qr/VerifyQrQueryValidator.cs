namespace LabDesk.Application.Machines.Qr;

public static class VerifyQrQueryValidator
{
    public static bool IsValid(VerifyQrQuery query) =>
        !string.IsNullOrWhiteSpace(query.Token);
}
