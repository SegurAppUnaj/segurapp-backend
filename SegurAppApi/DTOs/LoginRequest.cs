using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class LoginRequest
{
    /// <summary>
    /// Correo electronico registrado.
    /// </summary>
    /// <example>juan.perez@mail.com</example>
    [Required]
    [EmailAddress]
    public required string Email { get; init; }

    /// <summary>
    /// Contrasena del usuario.
    /// </summary>
    /// <example>MiClaveSegura123!</example>
    [Required]
    public required string Password { get; init; }
}
