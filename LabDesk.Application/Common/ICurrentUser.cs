namespace LabDesk.Application.Common;

public interface ICurrentUser
{
    Guid UserId { get; }
    string Role { get; }
}
