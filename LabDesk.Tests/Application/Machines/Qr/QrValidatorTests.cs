using LabDesk.Application.Machines.Qr;

namespace LabDesk.Tests.Application.Machines.Qr;

public sealed class QrValidatorTests
{
    [Fact]
    public void IssueQr_RejectsEmptyMachineId()
    {
        var command = new IssueQrCommand(Guid.Empty);

        Assert.False(IssueQrCommandValidator.IsValid(command));
    }

    [Fact]
    public void IssueQr_AcceptsNonEmptyMachineId()
    {
        var command = new IssueQrCommand(Guid.NewGuid());

        Assert.True(IssueQrCommandValidator.IsValid(command));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void VerifyQr_RejectsMissingOrBlankToken(string? token)
    {
        var query = new VerifyQrQuery(token!);

        Assert.False(VerifyQrQueryValidator.IsValid(query));
    }

    [Theory]
    [InlineData("body.signature")]
    [InlineData("unsigned")]
    [InlineData("  token  ")]
    public void VerifyQr_AcceptsNonBlankTokenWithoutChangingIt(string token)
    {
        var query = new VerifyQrQuery(token);

        Assert.True(VerifyQrQueryValidator.IsValid(query));
        Assert.Equal(token, query.Token);
    }
}
