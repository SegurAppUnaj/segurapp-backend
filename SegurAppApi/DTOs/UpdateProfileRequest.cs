using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class UpdateProfileRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [Required, MaxLength(20)]
    public required string Phone { get; init; }

    [MinLength(6)]
    public string? CurrentPassword { get; init; }

    [MinLength(6)]
    public string? NewPassword { get; init; }
}
