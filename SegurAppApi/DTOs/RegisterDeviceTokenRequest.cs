using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class RegisterDeviceTokenRequest
{
    /// <summary>
    /// Token FCM/APNS del dispositivo para push notifications.
    /// </summary>
    /// <example>fcm_token_abc123_xyz</example>
    [Required]
    public required string Token { get; init; }

    /// <summary>
    /// Plataforma del dispositivo.
    /// </summary>
    /// <example>android</example>
    [Required]
    [RegularExpression("^(android|ios)$", ErrorMessage = "Platform debe ser 'android' o 'ios'.")]
    public required string Platform { get; init; }
}
