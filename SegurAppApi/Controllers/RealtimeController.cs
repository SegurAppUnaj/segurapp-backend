using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SegurAppApi.Controllers;

/// <summary>
/// Emite tokens para Supabase Realtime. La app usa su propio login (no Supabase Auth), por eso
/// el backend firma un JWT con el secreto JWT del proyecto Supabase: así Realtime aplica RLS
/// y cada usuario recibe solo los cambios de sus propias alertas.
/// </summary>
[ApiController]
[Route("api/realtime")]
[Authorize]
public class RealtimeController(IConfiguration config) : ControllerBase
{
    private const int TokenLifetimeMinutes = 60;

    [HttpGet("token")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public IActionResult GetToken()
    {
        var jwtSecret = config["Supabase:JwtSecret"];
        if (string.IsNullOrWhiteSpace(jwtSecret))
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Supabase Realtime no está configurado en el servidor." });

        var userId = User.FindFirstValue("userId")!;
        var expiresAt = DateTime.UtcNow.AddMinutes(TokenLifetimeMinutes);

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim("role", "authenticated")
        };

        var token = new JwtSecurityToken(
            audience: "authenticated",
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return Ok(new
        {
            token = new JwtSecurityTokenHandler().WriteToken(token),
            userId = int.Parse(userId),
            expiresAt
        });
    }
}
