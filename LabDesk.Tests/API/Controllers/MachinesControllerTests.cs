using LabDesk.API.Controllers;
using LabDesk.Application.Machines.Dtos;
using LabDesk.Application.Machines.Handlers;
using LabDesk.Application.Machines.Mappings;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace LabDesk.Tests.API.Controllers;

public class MachinesControllerTests
{
    private readonly Mock<IMachineRepository> _repository = new(MockBehavior.Strict);
    private readonly Mock<ILabRepository> _labs = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWork = new(MockBehavior.Strict);
    private readonly MachinesController _controller;

    public MachinesControllerTests()
    {
        _controller = new MachinesController(
            new CreateMachineCommandHandler(_repository.Object, _labs.Object, _unitOfWork.Object),
            new GetMachineByIdQueryHandler(_repository.Object),
            new ListMachinesByLabQueryHandler(_repository.Object));
    }

    [Fact]
    public async Task GetById_MachineFound_ReturnsOkWithDto()
    {
        using var source = new CancellationTokenSource();
        var machine = Machine.Create("P201-M01", Guid.NewGuid());
        _repository.Setup(r => r.GetByIdAsync(machine.Id, source.Token)).ReturnsAsync(machine);

        var result = await _controller.GetById(machine.Id, source.Token);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(machine.ToDto(), Assert.IsType<MachineDto>(ok.Value));
    }

    [Fact]
    public async Task GetById_MachineMissing_ReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _repository.Setup(r => r.GetByIdAsync(id, CancellationToken.None)).ReturnsAsync((Machine?)null);

        var result = await _controller.GetById(id, CancellationToken.None);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task GetById_EmptyId_ReturnsBadRequest()
    {
        var result = await _controller.GetById(Guid.Empty, CancellationToken.None);

        Assert.IsType<BadRequestResult>(result.Result);
        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ListByLab_MachinesFound_ReturnsOkWithDtos()
    {
        using var source = new CancellationTokenSource();
        var labId = Guid.NewGuid();
        var first = Machine.Create("P201-M02", labId);
        var second = Machine.Create("P201-M01", labId);
        _repository.Setup(r => r.ListByLabAsync(labId, source.Token)).ReturnsAsync(new[] { first, second });

        var result = await _controller.ListByLab(labId, source.Token);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var machines = Assert.IsAssignableFrom<IReadOnlyList<MachineDto>>(ok.Value);
        Assert.Equal(new[] { first.ToDto(), second.ToDto() }, machines);
    }

    [Fact]
    public async Task ListByLab_NoMachines_ReturnsOkWithEmptyList()
    {
        var labId = Guid.NewGuid();
        _repository.Setup(r => r.ListByLabAsync(labId, CancellationToken.None))
            .ReturnsAsync(Array.Empty<Machine>());

        var result = await _controller.ListByLab(labId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<MachineDto>>(ok.Value));
    }

    [Fact]
    public async Task ListByLab_EmptyLabId_ReturnsBadRequest()
    {
        var result = await _controller.ListByLab(Guid.Empty, CancellationToken.None);

        Assert.IsType<BadRequestResult>(result.Result);
        _repository.VerifyNoOtherCalls();
    }
}
