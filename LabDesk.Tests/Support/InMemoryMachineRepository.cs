using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;

namespace LabDesk.Tests.Support;

public sealed class InMemoryMachineRepository : IMachineRepository
{
    private readonly Dictionary<Guid, Machine> _machines = [];

    public InMemoryMachineRepository()
    {
        var machine = Machine.Create("PC-01", Guid.NewGuid());
        DefaultMachineId = machine.Id;
        _machines.Add(machine.Id, machine);
    }

    public Guid DefaultMachineId { get; }

    public Task<Machine?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_machines.GetValueOrDefault(id));

    public Task<Machine?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        Task.FromResult(_machines.Values.FirstOrDefault(machine => machine.Code == code));

    public Task<IReadOnlyList<Machine>> ListByLabAsync(Guid labId, CancellationToken ct = default) =>
        Task.FromResult((IReadOnlyList<Machine>)_machines.Values.Where(machine => machine.LabId == labId).ToArray());

    public Task<bool> HasTicketsAsync(Guid machineId, CancellationToken ct = default) => Task.FromResult(false);

    public void Add(Machine machine) => _machines.Add(machine.Id, machine);

    public void Remove(Machine machine) => _machines.Remove(machine.Id);
}
