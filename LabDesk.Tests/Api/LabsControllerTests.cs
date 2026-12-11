using FluentAssertions;
using LabDesk.API.Contracts;
using LabDesk.API.Controllers;
using LabDesk.API.Security;
using LabDesk.Application.Labs;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace LabDesk.Tests.Api;

public sealed class LabsControllerTests
{
    [Fact]
    public async Task Create_ValidLab_ReturnsCreatedAtGet()
    {
        var repository = new Mock<ILabRepository>();
        var unitOfWork = new Mock<IUnitOfWork>();
        repository.Setup(x => x.GetByNameAsync("Room 1", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Lab?)null);
        unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var controller = CreateController(repository, unitOfWork);

        var response = await controller.Create(new CreateLabRequest { Name = "Room 1", Location = "Floor 2" }, default);

        var created = response.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        created.ActionName.Should().Be(nameof(LabsController.Get));
        created.Value.Should().BeOfType<LabDto>().Which.Name.Should().Be("Room 1");
    }

    [Fact]
    public void MutatingEndpoints_RequireAdminPolicy()
    {
        foreach (var methodName in new[] { nameof(LabsController.Create), nameof(LabsController.Update), nameof(LabsController.Delete) })
        {
            var method = typeof(LabsController).GetMethod(methodName);
            method.Should().NotBeNull();
            method!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
                .OfType<AuthorizeAttribute>()
                .Should().Contain(attribute => attribute.Policy == Policies.AdminOnly);
        }
    }

    private static LabsController CreateController(Mock<ILabRepository> repository, Mock<IUnitOfWork> unitOfWork)
    {
        return new LabsController(
            new CreateLabCommandHandler(repository.Object, unitOfWork.Object),
            new UpdateLabCommandHandler(repository.Object, unitOfWork.Object),
            new DeleteLabCommandHandler(repository.Object, unitOfWork.Object),
            new GetLabByIdQueryHandler(repository.Object),
            new ListLabsQueryHandler(repository.Object));
    }
}
