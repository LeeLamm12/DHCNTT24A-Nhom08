using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Application.Machines.Qr;

public sealed class IssueMachineQrCommandHandler(
    IMachineRepository machines,
    IQrTokenService tokens,
    IUnitOfWork unitOfWork,
    string publicBaseUrl)
{
    private readonly string _publicBaseUrl = ValidateBaseUrl(publicBaseUrl);

    private static string ValidateBaseUrl(string publicBaseUrl)
    {
        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var uri) ||
            !uri.IsWellFormedOriginalString() ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            uri.Host.Length == 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ArgumentException(
                "Expected an absolute HTTP or HTTPS URL without a query or fragment.",
                nameof(publicBaseUrl));

        return publicBaseUrl.TrimEnd('/');
    }

    public async Task<IssuedQrDto> HandleAsync(
        IssueQrCommand command, CancellationToken ct = default)
    {
        if (!IssueQrCommandValidator.IsValid(command))
            throw new BusinessRuleException("ID máy không hợp lệ.");

        var machine = await machines.GetByIdAsync(command.MachineId, ct)
            ?? throw new NotFoundException("Không tìm thấy máy.");

        var version = machine.RotateQr();
        var token = tokens.Generate(machine.Id, version);
        var reportUrl = $"{_publicBaseUrl}/report?token={Uri.EscapeDataString(token)}";

        await unitOfWork.SaveChangesAsync(ct);
        return new IssuedQrDto(token, version, reportUrl);
    }
}
