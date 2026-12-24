using LabDesk.Domain.Interfaces;

namespace LabDesk.Tests.Support;

public sealed class NoOpUnitOfWork : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
}
