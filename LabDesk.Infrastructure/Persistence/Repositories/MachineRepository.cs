using LabDesk.Domain.Entities;
using LabDesk.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LabDesk.Infrastructure.Persistence.Repositories;

public sealed class MachineRepository(AppDbContext dbContext) : IMachineRepository
{
    public Task<Machine?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        dbContext.Machines.FirstOrDefaultAsync(machine => machine.Id == id, ct);

    public Task<Machine?> GetByCodeAsync(string code, CancellationToken ct = default) =>
        dbContext.Machines.FirstOrDefaultAsync(machine => machine.Code == code, ct);

    public async Task<IReadOnlyList<Machine>> ListByLabAsync(Guid labId, CancellationToken ct = default) =>
        await dbContext.Machines
            .AsNoTracking()
            .Where(machine => machine.LabId == labId)
            .OrderBy(machine => machine.Code)
            .ThenBy(machine => machine.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    public Task<bool> HasTicketsAsync(Guid machineId, CancellationToken ct = default) =>
        dbContext.Tickets.AsNoTracking().AnyAsync(ticket => ticket.MachineId == machineId, ct);

    public void Add(Machine machine) => dbContext.Machines.Add(machine);

    public void Remove(Machine machine) => dbContext.Machines.Remove(machine);
}
