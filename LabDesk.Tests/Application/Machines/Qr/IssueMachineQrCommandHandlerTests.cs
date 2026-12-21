using LabDesk.Application.Abstractions;
using LabDesk.Application.Common;
using LabDesk.Application.Machines.Qr;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Moq;

namespace LabDesk.Tests.Application.Machines.Qr;

public class IssueMachineQrCommandHandlerTests
{
    private readonly Mock<IMachineRepository> _machines = new(MockBehavior.Strict);
    private readonly Mock<IQrTokenService> _tokens = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWork = new(MockBehavior.Strict);
    private readonly Machine _machine = Machine.Create("PC-01", Guid.NewGuid());

    private IssueMachineQrCommandHandler CreateHandler(string baseUrl = "https://lab.test") =>
        new(_machines.Object, _tokens.Object, _unitOfWork.Object, baseUrl);

    [Theory]
    [InlineData("")]
    [InlineData("/relative")]
    [InlineData("ftp://lab.test")]
    [InlineData("https://")]
    [InlineData("http://bad host")]
    [InlineData("https://lab.test/?x=1")]
    [InlineData("https://lab.test/#section")]
    public void Constructor_InvalidBaseUrl_Throws(string baseUrl)
    {
        Assert.Throws<ArgumentException>("publicBaseUrl", () => CreateHandler(baseUrl));
    }

    [Theory]
    [InlineData("https://lab.test/app/", "https://lab.test/app/report", false)]
    [InlineData("http://lab.test:8080", "http://lab.test:8080/report", true)]
    public async Task HandleAsync_RotatesOnceAndSavesWithCallerToken(
        string baseUrl, string reportPath, bool retired)
    {
        if (retired)
            _machine.Retire();

        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var expectedVersion = _machine.QrVersion + 1;
        const string token = "a+/= &?#";
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, ct)).ReturnsAsync(_machine);
        _tokens.Setup(t => t.Generate(_machine.Id, expectedVersion)).Returns(token);
        _unitOfWork.Setup(u => u.SaveChangesAsync(ct))
            .Callback(() => Assert.Equal(expectedVersion, _machine.QrVersion))
            .ReturnsAsync(1);

        var dto = await CreateHandler(baseUrl).HandleAsync(new(_machine.Id), ct);

        Assert.Equal(expectedVersion, _machine.QrVersion);
        Assert.Equal(expectedVersion, dto.Version);
        Assert.Equal(token, dto.Token);
        Assert.Equal($"{reportPath}?token=a%2B%2F%3D%20%26%3F%23", dto.ReportUrl);
        _machines.Verify(m => m.GetByIdAsync(_machine.Id, ct), Times.Once);
        _machines.Verify(m => m.Add(It.IsAny<Machine>()), Times.Never);
        _tokens.Verify(t => t.Generate(_machine.Id, expectedVersion), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(ct), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_EmptyId_ThrowsBeforeLookup()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            CreateHandler().HandleAsync(new(Guid.Empty)));

        _machines.VerifyNoOtherCalls();
        _tokens.VerifyNoOtherCalls();
        _unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_MissingMachine_ThrowsWithoutIssuingOrSaving()
    {
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, default)).ReturnsAsync((Machine?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            CreateHandler().HandleAsync(new(_machine.Id)));

        _machines.Verify(m => m.GetByIdAsync(_machine.Id, default), Times.Once);
        _tokens.VerifyNoOtherCalls();
        _unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_SaveFails_AwaitsSaveAndPropagatesFailure()
    {
        var save = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new InvalidOperationException("Save failed");
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, default)).ReturnsAsync(_machine);
        _tokens.Setup(t => t.Generate(_machine.Id, _machine.QrVersion + 1)).Returns("new");
        _unitOfWork.Setup(u => u.SaveChangesAsync(default)).Returns(save.Task);

        var pending = CreateHandler().HandleAsync(new(_machine.Id));

        _unitOfWork.Verify(u => u.SaveChangesAsync(default), Times.Once);
        Assert.False(pending.IsCompleted);
        save.SetException(failure);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => pending));
    }

    [Fact]
    public async Task HandleAsync_Reissue_ResolverRejectsPreviousVersion()
    {
        var id = _machine.Id;
        var firstVersion = _machine.QrVersion + 1;
        var secondVersion = firstVersion + 1;
        _machines.Setup(m => m.GetByIdAsync(id, default)).ReturnsAsync(_machine);
        _unitOfWork.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);
        _tokens.Setup(t => t.Generate(id, firstVersion)).Returns("first");
        _tokens.Setup(t => t.Generate(id, secondVersion)).Returns("second");
        _tokens.Setup(t => t.TryValidate("first", out id, out firstVersion)).Returns(true);
        _tokens.Setup(t => t.TryValidate("second", out id, out secondVersion)).Returns(true);
        var handler = CreateHandler();
        var resolver = new QrMachineResolver(_tokens.Object, _machines.Object);

        var first = await handler.HandleAsync(new(id));
        var second = await handler.HandleAsync(new(id));

        var previous = await resolver.ResolveAsync(new(first.Token));
        var current = await resolver.ResolveAsync(new(second.Token));
        Assert.Equal(QrMachineStatus.VersionMismatch, previous.Status);
        Assert.Equal(QrMachineStatus.Success, current.Status);
    }
}
