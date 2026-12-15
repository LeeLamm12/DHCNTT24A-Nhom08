namespace LabDesk.Application.Abstractions;

public interface IQrImageRenderer
{
    byte[] RenderPng(string content);
}
