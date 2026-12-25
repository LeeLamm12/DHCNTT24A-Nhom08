using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Queries;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Moq;

namespace LabDesk.Tests.Application.Machines;

public class GetMachineByCodeQueryHandlerTests
{
    private readonly Mock<IMachineRepository> _repository = new();

    [Fact]
    public async Task HandleAsync_MachineFound_ReturnsDto()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new GetMachineByCodeQueryHandler(_repository.Object);
        var machine = Machine.Create("P201-M01", Guid.NewGuid());
        var code = machine.Code;
        _repository.Setup(r => r.GetByCodeAsync(code, ct))
            .ReturnsAsync(machine);

        var result = await handler.HandleAsync(new GetMachineByCodeQuery($" {code} "), ct);

        Assert.Equal(machine.ToDto(), result);
        _repository.Verify(r => r.GetByCodeAsync(code, ct), Times.Once);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_MachineNotFound_ReturnsNull()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new GetMachineByCodeQueryHandler(_repository.Object);
        const string code = "P201-M02";
        _repository.Setup(r => r.GetByCodeAsync(code, ct))
            .ReturnsAsync((Machine?)null);

        var result = await handler.HandleAsync(new GetMachineByCodeQuery(code), ct);

        Assert.Null(result);
        _repository.Verify(r => r.GetByCodeAsync(code, ct), Times.Once);
        _repository.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    [InlineData("1234567890123456789012345678901")]
    public async Task HandleAsync_InvalidCode_ThrowsArgumentException(string? code)
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new GetMachineByCodeQueryHandler(_repository.Object);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.HandleAsync(new GetMachineByCodeQuery(code!), ct));

        Assert.Equal("code", exception.ParamName);
        _repository.Verify(r => r.GetByCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.VerifyNoOtherCalls();
    }
}
