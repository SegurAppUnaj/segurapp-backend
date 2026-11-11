using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class ResetPasswordRequest
{
    [Required, EmailAddress]
    public required string Email { get; init; }

    [Required, MinLength(6)]
    public required string ResetToken { get; init; }

    [Required, MinLength(6)]
    public required string NewPassword { get; init; }
}
