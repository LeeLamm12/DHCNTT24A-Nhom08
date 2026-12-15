using LabDesk.Application.Abstractions;
using QRCoder;

namespace LabDesk.Infrastructure.Qr;

public sealed class QrImageRenderer : IQrImageRenderer
{
    public byte[] RenderPng(string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        return PngByteQRCodeHelper.GetQRCode(content, QRCodeGenerator.ECCLevel.Q, 10);
    }
}
