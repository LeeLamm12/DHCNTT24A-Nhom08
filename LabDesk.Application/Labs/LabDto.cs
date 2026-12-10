using LabDesk.Domain.Entities;

namespace LabDesk.Application.Labs;

public sealed record LabDto(Guid Id, string Name, string Location);

public static class LabMappings
{
    public static LabDto ToDto(this Lab lab) => new(lab.Id, lab.Name, lab.Location);
}
