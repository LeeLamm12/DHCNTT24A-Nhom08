using System.Reflection;
using LabDesk.API.Controllers;
using LabDesk.Application.Abstractions;
using LabDesk.Application.Machines.Qr;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace LabDesk.Tests.API.Controllers;

public class QrCodesControllerTests : IDisposable
{
    private const string Token = "test-token";
    private readonly Mock<IMachineRepository> _machines = new(MockBehavior.Strict);
    private readonly Mock<ILabRepository> _labs = new(MockBehavior.Strict);
    private readonly Mock<IQrTokenService> _tokens = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWork = new(MockBehavior.Strict);
    private readonly CancellationTokenSource _source = new();
    private CancellationToken Ct => _source.Token;
    private readonly Lab _lab = Lab.Create("Lab A", null);
    private readonly Machine _machine;
    private readonly QrCodesController _controller;

    public QrCodesControllerTests()
    {
        _machine = Machine.Create("PC-08", _lab.Id);
        var issue = new IssueMachineQrCommandHandler(
            _machines.Object, _tokens.Object, _unitOfWork.Object, "https://lab.test");
        var resolver = new QrMachineResolver(_tokens.Object, _machines.Object);
        _controller = new(issue, new ResolveMachineQrQueryHandler(resolver, _labs.Object));
    }

    public void Dispose() => _source.Dispose();

    private void SetupValidToken()
    {
        var id = _machine.Id;
        var version = _machine.QrVersion;
        _tokens.Setup(t => t.TryValidate(Token, out id, out version)).Returns(true);
    }

    [Fact]
    public async Task Issue_ExistingMachine_Returns201WithResolveRoute()
    {
        var version = _machine.QrVersion + 1;
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, Ct)).ReturnsAsync(_machine);
        _tokens.Setup(t => t.Generate(_machine.Id, version)).Returns(Token);
        _unitOfWork.Setup(u => u.SaveChangesAsync(Ct)).ReturnsAsync(1);

        var result = Assert.IsType<CreatedAtActionResult>(await _controller.Issue(_machine.Id, Ct));

        Assert.Equal(201, result.StatusCode);
        Assert.Equal(nameof(QrCodesController.Resolve), result.ActionName);
        Assert.Equal(Token, result.RouteValues!["token"]);
        Assert.Equal(new IssuedQrDto(Token, version, $"https://lab.test/report?token={Token}"), result.Value);
        _unitOfWork.Verify(u => u.SaveChangesAsync(Ct), Times.Once);
    }

    [Fact]
    public async Task Issue_EmptyId_Returns400()
    {
        var result = Assert.IsType<BadRequestObjectResult>(await _controller.Issue(Guid.Empty, Ct));
        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public async Task Issue_MissingMachine_Returns404()
    {
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, Ct)).ReturnsAsync((Machine?)null);
        var result = Assert.IsType<NotFoundObjectResult>(await _controller.Issue(_machine.Id, Ct));
        Assert.Equal(404, result.StatusCode);
    }

    [Fact]
    public async Task Resolve_CurrentToken_Returns200WithVerifiedMachine()
    {
        SetupValidToken();
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, Ct)).ReturnsAsync(_machine);
        _labs.Setup(l => l.GetByIdAsync(_lab.Id, Ct)).ReturnsAsync(_lab);

        var result = Assert.IsType<OkObjectResult>(await _controller.Resolve(Token, Ct));

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(new VerifiedQrDto(
            _machine.Id, _machine.Code, _lab.Id, _lab.Name, _machine.Status), result.Value);
    }

    [Fact]
    public async Task Resolve_TamperedToken_Returns400()
    {
        const string tampered = Token + "x";
        var id = Guid.Empty;
        var version = 0;
        _tokens.Setup(t => t.TryValidate(tampered, out id, out version)).Returns(false);

        var result = Assert.IsType<BadRequestObjectResult>(await _controller.Resolve(tampered, Ct));
        Assert.Equal(400, result.StatusCode);
        _machines.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Resolve_PreviousVersion_Returns400()
    {
        SetupValidToken();
        _machine.RotateQr();
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, Ct)).ReturnsAsync(_machine);

        var result = Assert.IsType<BadRequestObjectResult>(await _controller.Resolve(Token, Ct));
        Assert.Equal(400, result.StatusCode);
        _machines.Verify(m => m.GetByIdAsync(_machine.Id, Ct), Times.Once);
    }

    [Fact]
    public async Task Resolve_MissingMachine_Returns404()
    {
        SetupValidToken();
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, Ct)).ReturnsAsync((Machine?)null);
        var result = Assert.IsType<NotFoundObjectResult>(await _controller.Resolve(Token, Ct));
        Assert.Equal(404, result.StatusCode);
    }

    [Fact]
    public async Task Resolve_Cancellation_Propagates()
    {
        SetupValidToken();
        _machines.Setup(m => m.GetByIdAsync(_machine.Id, Ct)).ThrowsAsync(new OperationCanceledException(Ct));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _controller.Resolve(Token, Ct));
    }

    [Fact]
    public void Issue_RequiresAdmin()
    {
        var action = typeof(QrCodesController).GetMethod(nameof(QrCodesController.Issue))!;
        Assert.Equal(Roles.Admin, action.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(typeof(QrCodesController).GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void Resolve_AllowsAnonymous()
    {
        var action = typeof(QrCodesController).GetMethod(nameof(QrCodesController.Resolve))!;
        Assert.NotNull(action.GetCustomAttribute<AllowAnonymousAttribute>());
    }
}
