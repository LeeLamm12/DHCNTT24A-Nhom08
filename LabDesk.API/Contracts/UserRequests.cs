using System.ComponentModel.DataAnnotations;

namespace LabDesk.API.Contracts;

public sealed class CreateUserRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    [MinLength(8)]
    public string Password { get; init; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string FullName { get; init; } = string.Empty;

    [Required]
    public string Role { get; init; } = string.Empty;
}

public sealed class UpdateUserStatusRequest
{
    public bool IsActive { get; init; }
}
