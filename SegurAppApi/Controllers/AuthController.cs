using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SegurAppApi.DTOs;
using SegurAppApi.Services;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var success = await _authService.RegisterAsync(request.Name, request.Email, request.Phone, request.Password);

        if (!success)
            return Conflict(new { message = "El email ya está registrado." });

        return StatusCode(201, new { message = "Usuario creado correctamente." });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var token = await _authService.AuthenticateAsync(request.Email, request.Password);

        if (token is null)
            return Unauthorized(new { message = "Credenciales inválidas." });

        return Ok(new { token });
    }
}
