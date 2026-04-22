using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SegurAppApi.DTOs;
using SegurAppApi.Services;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController(IAuthService authService) : ControllerBase
{

    /// <summary>
    /// Registra un nuevo usuario en la plataforma.
    /// </summary>
    /// <remarks>
    /// Ejemplo de request:
    ///
    ///     POST /api/auth/register
    ///     {
    ///       "name": "Juan Perez",
    ///       "email": "juan.perez@mail.com",
    ///       "phone": "+5491122334455",
    ///       "password": "MiClaveSegura123!"
    ///     }
    ///
    /// Ejemplo de response (201):
    ///
    ///     {
    ///       "message": "Usuario creado correctamente."
    ///     }
    /// </remarks>
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var success = await authService.RegisterAsync(request.Name, request.Email, request.Phone, request.Password);

        if (!success)
            return Conflict(new { message = "El email ya está registrado." });

        return StatusCode(201, new { message = "Usuario creado correctamente." });
    }

    /// <summary>
    /// Inicia sesion y devuelve un JWT Bearer.
    /// </summary>
    /// <remarks>
    /// Ejemplo de request:
    ///
    ///     POST /api/auth/login
    ///     {
    ///       "email": "juan.perez@mail.com",
    ///       "password": "MiClaveSegura123!"
    ///     }
    ///
    /// Ejemplo de response (200):
    ///
    ///     {
    ///       "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
    ///     }
    /// </remarks>
    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var token = await authService.AuthenticateAsync(request.Email, request.Password);

        if (token is null)
            return Unauthorized(new { message = "Credenciales inválidas." });

        return Ok(new { token });
    }
}
