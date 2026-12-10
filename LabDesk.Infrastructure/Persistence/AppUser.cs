using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace LabDesk.Infrastructure.Persistence;

public sealed class AppUser : IdentityUser<Guid>
{
    [Required]
    [StringLength(100)]
    public string FullName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
}
