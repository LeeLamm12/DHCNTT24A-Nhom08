using FluentAssertions;
using LabDesk.Application.Common;
using LabDesk.Application.Labs;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;
using Moq;

namespace LabDesk.Tests.Application;

public sealed class LabUseCaseTests
{
    [Fact]
    public async Task Create_Valid_AddsAndSavesOnce()
    {
        var repository = new Mock<ILabRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        repository.Setup(x => x.GetByNameAsync("Lab A", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Lab?)null);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var handler = new CreateLabCommandHandler(repository.Object, unitOfWork.Object);

        var result = await handler.HandleAsync(new CreateLabCommand("Lab A", "Floor 2"));

        result.Name.Should().Be("Lab A");
        result.Location.Should().Be("Floor 2");
        repository.Verify(x => x.Add(It.Is<Lab>(lab => lab.Name == "Lab A")), Times.Once);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateName_ThrowsConflictAndNeverSaves()
    {
        var repository = new Mock<ILabRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        repository.Setup(x => x.GetByNameAsync("Lab A", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Lab.Create("Lab A", "Floor 2"));
        var handler = new CreateLabCommandHandler(repository.Object, unitOfWork.Object);

        var act = () => handler.HandleAsync(new CreateLabCommand("Lab A", "Floor 2"));

        await act.Should().ThrowAsync<ConflictException>();
        repository.Verify(x => x.Add(It.IsAny<Lab>()), Times.Never);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_NotFound_ThrowsNotFound()
    {
        var repository = new Mock<ILabRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        repository.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Lab?)null);
        var handler = new UpdateLabCommandHandler(repository.Object, unitOfWork.Object);

        var act = () => handler.HandleAsync(new UpdateLabCommand(Guid.NewGuid(), "Lab B", "Floor 3"));

        await act.Should().ThrowAsync<NotFoundException>();
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_DuplicateName_ThrowsConflict()
    {
        var repository = new Mock<ILabRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var lab = Lab.Create("Lab A", "Floor 2");
        repository.Setup(x => x.GetByIdAsync(lab.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lab);
        repository.Setup(x => x.GetByNameAsync("Lab B", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Lab.Create("Lab B", "Floor 3"));
        var handler = new UpdateLabCommandHandler(repository.Object, unitOfWork.Object);

        var act = () => handler.HandleAsync(new UpdateLabCommand(lab.Id, "Lab B", "Floor 3"));

        await act.Should().ThrowAsync<ConflictException>();
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_WithMachines_ThrowsConflictAndNeverRemoves()
    {
        var repository = new Mock<ILabRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var lab = Lab.Create("Lab A", "Floor 2");
        repository.Setup(x => x.GetByIdAsync(lab.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lab);
        repository.Setup(x => x.HasMachinesAsync(lab.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var handler = new DeleteLabCommandHandler(repository.Object, unitOfWork.Object);

        var act = () => handler.HandleAsync(new DeleteLabCommand(lab.Id));

        await act.Should().ThrowAsync<ConflictException>();
        repository.Verify(x => x.Remove(It.IsAny<Lab>()), Times.Never);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_Valid_RemovesAndSavesOnce()
    {
        var repository = new Mock<ILabRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        var lab = Lab.Create("Lab A", "Floor 2");
        repository.Setup(x => x.GetByIdAsync(lab.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lab);
        repository.Setup(x => x.HasMachinesAsync(lab.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var handler = new DeleteLabCommandHandler(repository.Object, unitOfWork.Object);

        await handler.HandleAsync(new DeleteLabCommand(lab.Id));

        repository.Verify(x => x.Remove(lab), Times.Once);
        unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetById_WhenExists_ReturnsCorrectLab()
    {
        var repository = new Mock<ILabRepository>();
        var lab = Lab.Create("Lab A", "Floor 2");
        repository.Setup(x => x.GetByIdAsync(lab.Id, It.IsAny<CancellationToken>())).ReturnsAsync(lab);
        var handler = new GetLabByIdQueryHandler(repository.Object);

        var result = await handler.HandleAsync(new GetLabByIdQuery(lab.Id));

        result.Id.Should().Be(lab.Id);
        result.Name.Should().Be("Lab A");
    }

    [Fact]
    public async Task GetById_WhenNotExists_ThrowsNotFound()
    {
        var repository = new Mock<ILabRepository>();
        repository.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Lab?)null);
        var handler = new GetLabByIdQueryHandler(repository.Object);

        var act = () => handler.HandleAsync(new GetLabByIdQuery(Guid.NewGuid()));

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task List_Search_ReturnsPagedResult()
    {
        var repository = new Mock<ILabRepository>();
        var labs = new[] { Lab.Create("Lab A", "Floor 2"), Lab.Create("Lab B", "Floor 3") };
        repository.Setup(x => x.ListAsync("Lab", 2, 10, LabSortBy.Name, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<Lab>)labs, 12));
        var handler = new ListLabsQueryHandler(repository.Object);

        var result = await handler.HandleAsync(new ListLabsQuery("Lab", new PageRequest(2, 10)));

        result.Items.Should().HaveCount(2);
        result.Page.Should().Be(2);
        result.PageSize.Should().Be(10);
        result.TotalCount.Should().Be(12);
        result.TotalPages.Should().Be(2);
        result.Items[0].Name.Should().Be("Lab A");
    }
}
