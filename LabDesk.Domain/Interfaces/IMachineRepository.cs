using LabDesk.Domain.Entities;

namespace LabDesk.Domain.Interfaces;

public interface IMachineRepository
{
    Task<Machine?> GetByIdAsync(
        Guid id, CancellationToken ct = default);

    Task<Machine?> GetByCodeAsync(
        string code, CancellationToken ct = default);

    Task<IReadOnlyList<Machine>> ListByLabAsync(
        Guid labId, CancellationToken ct = default);

    Task<bool> HasTicketsAsync(
        Guid machineId, CancellationToken ct = default);

    void Add(Machine machine);

    void Remove(Machine machine);
}