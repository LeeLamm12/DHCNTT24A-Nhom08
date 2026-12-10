using LabDesk.Application.Common;
using LabDesk.Domain.Entities;

namespace LabDesk.Tests.Support;

public sealed class FakeCurrentUser : ICurrentUser
{
    public Guid UserId { get; set; }
    public string Role { get; set; } = Roles.Student;
}
