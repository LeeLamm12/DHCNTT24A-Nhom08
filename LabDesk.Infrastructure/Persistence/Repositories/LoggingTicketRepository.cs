using System.Diagnostics;
using LabDesk.Domain.Entities;
using LabDesk.Domain.Enums;
using LabDesk.Domain.Interfaces;
using LabDesk.Domain.Queries;
using Microsoft.Extensions.Logging;

namespace LabDesk.Infrastructure.Persistence.Repositories;

public sealed class LoggingTicketRepository(
    ITicketRepository repository,
    ILogger<LoggingTicketRepository> logger) : ITicketRepository
{
    public Task<Ticket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(GetByIdAsync), () => repository.GetByIdAsync(id, cancellationToken));

    public Task<Ticket?> GetByIdAsync(Guid id, TicketAccessScope accessScope, CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(GetByIdAsync), () => repository.GetByIdAsync(id, accessScope, cancellationToken));

    public void Add(Ticket ticket) => Execute(nameof(Add), () => repository.Add(ticket));

    public Task<int> CountOpenByReporterAsync(Guid reporterId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(CountOpenByReporterAsync), () => repository.CountOpenByReporterAsync(reporterId, cancellationToken));

    public Task<bool> ExistsOpenAsync(
        Guid machineId,
        IssueCategory category,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(ExistsOpenAsync), () => repository.ExistsOpenAsync(machineId, category, cancellationToken));

    public Task<(IReadOnlyList<Ticket> Items, int TotalCount)> ListAsync(
        TicketQueryFilter filter,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(ListAsync), () => repository.ListAsync(filter, cancellationToken));

    public Task<bool> HasTicketsForMachineAsync(Guid machineId, CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(HasTicketsForMachineAsync), () => repository.HasTicketsForMachineAsync(machineId, cancellationToken));

    public Task<IReadOnlyList<Ticket>> GetOverdueCandidatesAsync(
        DateTime nowUtc,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(GetOverdueCandidatesAsync), () => repository.GetOverdueCandidatesAsync(nowUtc, cancellationToken));

    public Task<IReadOnlyList<Ticket>> GetResolvedBeforeAsync(
        DateTime cutoffUtc,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(nameof(GetResolvedBeforeAsync), () => repository.GetResolvedBeforeAsync(cutoffUtc, cancellationToken));

    private async Task<T> ExecuteAsync<T>(string operation, Func<Task<T>> action)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await action().ConfigureAwait(false);
            logger.LogInformation("Ticket repository operation {Operation} completed in {ElapsedMilliseconds} ms", operation, stopwatch.ElapsedMilliseconds);
            return result;
        }
        catch (Exception exception)
        {
            logger.LogError("Ticket repository operation {Operation} failed after {ElapsedMilliseconds} ms with {ExceptionType}",
                operation, stopwatch.ElapsedMilliseconds, exception.GetType().Name);
            throw;
        }
    }

    private void Execute(string operation, Action action)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            action();
            logger.LogInformation("Ticket repository operation {Operation} completed in {ElapsedMilliseconds} ms", operation, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception exception)
        {
            logger.LogError("Ticket repository operation {Operation} failed after {ElapsedMilliseconds} ms with {ExceptionType}",
                operation, stopwatch.ElapsedMilliseconds, exception.GetType().Name);
            throw;
        }
    }
}
