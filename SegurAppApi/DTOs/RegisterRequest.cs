using System.ComponentModel.DataAnnotations;

namespace SegurAppApi.DTOs;

public class RegisterRequest
{
    /// <summary>
    /// Nombre completo del usuario.
    /// </summary>
    /// <example>Juan Perez</example>
    [Required]
    public required string Name { get; init; }

    /// <summary>
    /// Correo electronico para login.
    /// </summary>
    /// <example>juan.perez@mail.com</example>
    [Required]
    [EmailAddress]
    public required string Email { get; init; }

    /// <summary>
    /// Telefono principal del usuario.
    /// </summary>
    /// <example>+5491122334455</example>
    [Required]
    public required string Phone { get; init; }

    /// <summary>
    /// Contrasena de acceso.
    /// </summary>
    /// <example>MiClaveSegura123!</example>
    [Required]
    public required string Password { get; init; }
}
