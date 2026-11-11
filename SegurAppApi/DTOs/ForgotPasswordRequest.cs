using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class ForgotPasswordRequest
{
    [Required, EmailAddress]
    public required string Email { get; init; }
}
