using System.ComponentModel.DataAnnotations;

namespace LabDesk.API.Contracts;

public sealed class CreateMachineRequest
{
    [Required(ErrorMessage = "Machine code is required.")]
    [StringLength(30, ErrorMessage = "Machine code is too long.")]
    public string Code
    {
        get;
        init => field = value?.Trim() ?? string.Empty;
    } = string.Empty;

    public Guid LabId { get; init; }
}
