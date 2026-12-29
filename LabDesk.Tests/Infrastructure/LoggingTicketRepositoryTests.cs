using FluentAssertions;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;
using LabDesk.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LabDesk.Tests.Infrastructure;

public sealed class LoggingTicketRepositoryTests
{
    [Fact]
    public async Task Methods_ForwardArgumentsCancellationAndResults()
    {
        var inner = new Mock<ITicketRepository>(MockBehavior.Strict);
        var repository = new LoggingTicketRepository(inner.Object, NullLogger<LoggingTicketRepository>.Instance);
        var id = Guid.NewGuid();
        var machineId = Guid.NewGuid();
        var reporterId = Guid.NewGuid();
        var token = new CancellationTokenSource().Token;
        var ticket = (Ticket)null!;
        var scope = TicketAccessScope.ForReporter(reporterId);
        var filter = new TicketQueryFilter(scope, null, null, null, "private search", 2, 5,
            LabId: Guid.NewGuid(), MachineId: machineId,
            CreatedAtFromUtc: DateTime.SpecifyKind(DateTime.UtcNow.AddDays(-7), DateTimeKind.Utc),
            CreatedAtToUtc: DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Utc));
        var expectedItems = (IReadOnlyList<Ticket>)Array.Empty<Ticket>();
        var nowUtc = DateTime.UtcNow;
        var cutoffUtc = nowUtc.AddDays(-1);

        inner.Setup(repo => repo.GetByIdAsync(id, token)).ReturnsAsync(ticket);
        inner.Setup(repo => repo.GetByIdAsync(id, scope, token)).ReturnsAsync(ticket);
        inner.Setup(repo => repo.Add(ticket));
        inner.Setup(repo => repo.CountOpenByReporterAsync(reporterId, token)).ReturnsAsync(3);
        inner.Setup(repo => repo.ExistsOpenAsync(machineId, IssueCategory.Hardware, token)).ReturnsAsync(true);
        inner.Setup(repo => repo.ListAsync(filter, token)).ReturnsAsync((expectedItems, 4));
        inner.Setup(repo => repo.HasTicketsForMachineAsync(machineId, token)).ReturnsAsync(false);
        inner.Setup(repo => repo.GetOverdueCandidatesAsync(nowUtc, token)).ReturnsAsync(expectedItems);
        inner.Setup(repo => repo.GetResolvedBeforeAsync(cutoffUtc, token)).ReturnsAsync(expectedItems);

        (await repository.GetByIdAsync(id, token)).Should().BeSameAs(ticket);
        (await repository.GetByIdAsync(id, scope, token)).Should().BeSameAs(ticket);
        repository.Add(ticket);
        (await repository.CountOpenByReporterAsync(reporterId, token)).Should().Be(3);
        (await repository.ExistsOpenAsync(machineId, IssueCategory.Hardware, token)).Should().BeTrue();
        (await repository.ListAsync(filter, token)).Should().Be((expectedItems, 4));
        (await repository.HasTicketsForMachineAsync(machineId, token)).Should().BeFalse();
        (await repository.GetOverdueCandidatesAsync(nowUtc, token)).Should().BeSameAs(expectedItems);
        (await repository.GetResolvedBeforeAsync(cutoffUtc, token)).Should().BeSameAs(expectedItems);

        inner.VerifyAll();
    }

    [Fact]
    public async Task FailedOperation_RethrowsOriginalException()
    {
        const string sensitiveMessage = "private ticket content";
        var exception = new InvalidOperationException(sensitiveMessage);
        var inner = new Mock<ITicketRepository>(MockBehavior.Strict);
        inner.Setup(repo => repo.CountOpenByReporterAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);
        var repository = new LoggingTicketRepository(inner.Object, NullLogger<LoggingTicketRepository>.Instance);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.CountOpenByReporterAsync(Guid.NewGuid()));

        thrown.Should().BeSameAs(exception);
    }
}
