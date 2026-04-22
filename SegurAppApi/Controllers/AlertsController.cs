using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;
using SegurAppApi.DTOs;
using SegurAppApi.Entities;
using SegurAppApi.Helpers;
using SegurAppApi.Services;
using System.Security.Claims;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/alerts")]
[Authorize]
public class AlertsController(SegurAppDbContext db, IFcmService fcmService) : ControllerBase
{
    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    /// <summary>
    /// Dispara una alerta en base a una keyword y devuelve el contacto asociado.
    /// </summary>
    /// <remarks>
    /// Este endpoint guarda el evento en historial y notifica por push al/los dispositivo/s del usuario.
    ///
    /// Ejemplo de request:
    ///
    ///     POST /api/alerts
    ///     Authorization: Bearer {token}
    ///     {
    ///       "word": "ayuda",
    ///       "userLat": -34.6151,
    ///       "userLng": -58.4333
    ///     }
    ///
    /// Ejemplo de response (200):
    ///
    ///     {
    ///       "alertId": 120,
    ///       "contact": {
    ///         "name": "Maria Gomez",
    ///         "phone": "+5491166677788",
    ///         "lat": -34.6037,
    ///         "lng": -58.3816
    ///       },
    ///       "triggeredAt": "2026-04-21T18:44:11.251Z"
    ///     }
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TriggerAlert([FromBody] CreateAlertRequest request)
    {
        var userId = GetUserId();

        var normalized = KeywordWordNormalizer.Normalize(request.Word);
        if (string.IsNullOrEmpty(normalized))
            return BadRequest(new { message = "La palabra clave no puede estar vacía." });

        var keywords = await db.Keywords.AsNoTracking()
            .Include(k => k.Contact)
            .Where(k => k.UserId == userId)
            .ToListAsync();

        var keyword = keywords.FirstOrDefault(k => KeywordWordNormalizer.Normalize(k.Word) == normalized);

        if (keyword is null)
            return NotFound(new { message = "Keyword no encontrada para este usuario." });

        var alert = new AlertHistory
        {
            UserId = userId,
            KeywordId = keyword.Id,
            Timestamp = DateTime.UtcNow,
            UserLat = request.UserLat,
            UserLng = request.UserLng
        };

        db.AlertHistories.Add(alert);
        await db.SaveChangesAsync();

        var deviceTokens = await db.DeviceTokens
            .Where(d => d.UserId == userId)
            .Select(d => d.Token)
            .ToListAsync();

        foreach (var token in deviceTokens)
            await fcmService.SendAsync(token, "Alerta activada", "Alerta activada - ubicación enviada");

        return Ok(new
        {
            alertId = alert.Id,
            contact = new
            {
                keyword.Contact.Name,
                keyword.Contact.Phone,
                keyword.Contact.Lat,
                keyword.Contact.Lng
            },
            triggeredAt = alert.Timestamp
        });
    }
}
