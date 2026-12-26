using System.ComponentModel.DataAnnotations;

namespace LabDesk.API.Contracts;

public sealed class CreateLabRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    [NoHtml]
    public string Name { get; init; } = string.Empty;

    [StringLength(200)]
    [NoHtml]
    public string? Location { get; init; }
}

public sealed class UpdateLabRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    [NoHtml]
    public string Name { get; init; } = string.Empty;

    [StringLength(200)]
    [NoHtml]
    public string? Location { get; init; }
}
