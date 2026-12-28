using FluentAssertions;
using LabDesk.Application.Tickets;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Tests.Support;
using Moq;

namespace LabDesk.Tests.Application;

public sealed class MarkOverdueTicketsCommandHandlerTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
    private readonly Mock<ITicketRepository> _tickets = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly ManualClock _clock = new(new DateTimeOffset(NowUtc));
    private MarkOverdueTicketsCommandHandler CreateHandler() =>
        new(_tickets.Object, _unitOfWork.Object, _clock);

    [Fact]
    public async Task HandleAsync_WhenCandidatesExist_MarksAndSavesOnce()
    {
        var candidate1 = CreateTicket("Ticket one");
        var candidate2 = CreateTicket("Ticket two");
        var candidates = new[] { candidate1, candidate2 };
        _tickets.Setup(x => x.GetOverdueCandidatesAsync(NowUtc, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidates);
        _unitOfWork.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(2);

        var result = await CreateHandler().HandleAsync(new MarkOverdueTicketsCommand());

        result.Should().Be(2);
        candidate1.IsOverdue.Should().BeTrue();
        candidate1.OverdueAtUtc.Should().Be(NowUtc);
        candidate2.IsOverdue.Should().BeTrue();
        candidate2.OverdueAtUtc.Should().Be(NowUtc);
        _tickets.Verify(x => x.GetOverdueCandidatesAsync(NowUtc, It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenNoCandidates_DoesNotSave()
    {
        _tickets.Setup(x => x.GetOverdueCandidatesAsync(NowUtc, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Ticket>());

        var result = await CreateHandler().HandleAsync(new MarkOverdueTicketsCommand());

        result.Should().Be(0);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static Ticket CreateTicket(string title) => Ticket.Create(
        Guid.NewGuid(), Guid.NewGuid(), IssueCategory.Hardware, Priority.Normal,
        title, "Description", NowUtc.AddHours(-2), NowUtc.AddHours(-1));
}
