using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Queries;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Moq;

namespace LabDesk.Tests.Application.Machines;

public class GetMachineByIdQueryHandlerTests
{
    private readonly Mock<IMachineRepository> _repository = new();

    [Fact]
    public async Task HandleAsync_MachineFound_ReturnsDto()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new GetMachineByIdQueryHandler(_repository.Object);
        var machine = Machine.Create("P201-M01", Guid.NewGuid());
        var machineId = machine.Id;
        _repository.Setup(r => r.GetByIdAsync(machineId, ct))
            .ReturnsAsync(machine);

        var result = await handler.HandleAsync(new GetMachineByIdQuery(machineId), ct);

        Assert.Equal(machine.ToDto(), result);
        _repository.Verify(r => r.GetByIdAsync(machineId, ct), Times.Once);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_MachineNotFound_ReturnsNull()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new GetMachineByIdQueryHandler(_repository.Object);
        var machineId = Guid.NewGuid();
        _repository.Setup(r => r.GetByIdAsync(machineId, ct))
            .ReturnsAsync((Machine?)null);

        var result = await handler.HandleAsync(new GetMachineByIdQuery(machineId), ct);

        Assert.Null(result);
        _repository.Verify(r => r.GetByIdAsync(machineId, ct), Times.Once);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_EmptyMachineId_ThrowsArgumentException()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new GetMachineByIdQueryHandler(_repository.Object);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.HandleAsync(new GetMachineByIdQuery(Guid.Empty), ct));

        Assert.Equal("machineId", exception.ParamName);
        _repository.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.VerifyNoOtherCalls();
    }
}
