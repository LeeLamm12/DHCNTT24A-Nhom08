using LabDesk.Application.Abstractions;
using LabDesk.Infrastructure.Qr;

namespace LabDesk.Tests.Infrastructure;

public class QrImageRendererTests
{
    private readonly IQrImageRenderer _renderer = new QrImageRenderer();
    private const string Url = "https://labdesk.example/machines/1";

    [Fact]
    public void RenderPng_WithValidUrl_ReturnsPng()
    {
        AssertPng(_renderer.RenderPng(Url));
    }

    [Fact]
    public void RenderPng_WithLongUrl_ReturnsPng()
    {
        var longUrl = Url + "?token=" + new string('a', 1024);

        AssertPng(_renderer.RenderPng(longUrl));
    }

    [Fact]
    public void RenderPng_WithNull_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("content", () => _renderer.RenderPng(null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void RenderPng_WithBlankContent_ThrowsArgumentException(string content)
    {
        Assert.Throws<ArgumentException>("content", () => _renderer.RenderPng(content));
    }

    [Fact]
    public void RenderPng_WithDifferentUrls_ReturnsDifferentImages()
    {
        var first = _renderer.RenderPng(Url);
        var second = _renderer.RenderPng("https://labdesk.example/machines/2");

        Assert.NotEqual(first, second);
    }

    private static void AssertPng(byte[] image)
    {
        byte[] signature = [137, 80, 78, 71, 13, 10, 26, 10];
        Assert.True(image.Length > signature.Length);
        Assert.Equal(signature, image[..signature.Length]);
    }
}
