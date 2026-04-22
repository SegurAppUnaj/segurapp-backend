using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;
using SegurAppApi.DTOs;
using SegurAppApi.Entities;
using System.Security.Claims;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/device-token")]
[Authorize]
public class DeviceTokenController(SegurAppDbContext db) : ControllerBase
{
    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    /// <summary>
    /// Registra el token del dispositivo para notificaciones push.
    /// </summary>
    /// <remarks>
    /// Ejemplo de request:
    ///
    ///     POST /api/device-token
    ///     Authorization: Bearer {token}
    ///     {
    ///       "token": "fcm_token_abc123_xyz",
    ///       "platform": "android"
    ///     }
    ///
    /// Ejemplo de response (201):
    ///
    ///     {
    ///       "message": "Token registrado correctamente.",
    ///       "platform": "android"
    ///     }
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RegisterToken([FromBody] RegisterDeviceTokenRequest request)
    {
        var userId = GetUserId();

        var exists = await db.DeviceTokens
            .AnyAsync(d => d.Token == request.Token && d.UserId == userId);

        if (exists)
            return Ok(new { message = "El token ya estaba registrado." });

        var deviceToken = new DeviceToken
        {
            UserId = userId,
            Token = request.Token,
            Platform = request.Platform.ToLower()
        };

        db.DeviceTokens.Add(deviceToken);
        await db.SaveChangesAsync();

        return StatusCode(201, new { message = "Token registrado correctamente.", deviceToken.Platform });
    }
}
