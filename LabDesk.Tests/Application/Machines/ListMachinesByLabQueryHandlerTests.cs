using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Application.Machines.Queries;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Moq;

namespace LabDesk.Tests.Application.Machines;

public class ListMachinesByLabQueryHandlerTests
{
    private readonly Mock<IMachineRepository> _repository = new();

    [Fact]
    public async Task HandleAsync_MultipleMachines_ReturnsDtosInOrder()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new ListMachinesByLabQueryHandler(_repository.Object);
        var labId = Guid.NewGuid();
        var first = Machine.Create("P201-M02", labId);
        var second = Machine.Create("P201-M01", labId);
        _repository.Setup(r => r.ListByLabAsync(labId, ct))
            .ReturnsAsync(new[] { first, second });

        var result = await handler.HandleAsync(new ListMachinesByLabQuery(labId), ct);

        Assert.Collection(result,
            dto => Assert.Equal(first.ToDto(), dto),
            dto => Assert.Equal(second.ToDto(), dto));
        _repository.Verify(r => r.ListByLabAsync(labId, ct), Times.Once);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_NoMachines_ReturnsEmptyList()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new ListMachinesByLabQueryHandler(_repository.Object);
        var labId = Guid.NewGuid();
        _repository.Setup(r => r.ListByLabAsync(labId, ct))
            .ReturnsAsync(Array.Empty<Machine>());

        var result = await handler.HandleAsync(new ListMachinesByLabQuery(labId), ct);

        Assert.Empty(result);
        _repository.Verify(r => r.ListByLabAsync(labId, ct), Times.Once);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task HandleAsync_EmptyLabId_ThrowsArgumentException()
    {
        using var source = new CancellationTokenSource();
        var ct = source.Token;
        var handler = new ListMachinesByLabQueryHandler(_repository.Object);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.HandleAsync(new ListMachinesByLabQuery(Guid.Empty), ct));

        Assert.Equal("labId", exception.ParamName);
        _repository.Verify(r => r.ListByLabAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.VerifyNoOtherCalls();
    }
}
