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

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHistory()
    {
        var userId = GetUserId();

        var alerts = await db.AlertHistories
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .Include(a => a.Keyword)
            .ThenInclude(k => k.Contact)
            .OrderByDescending(a => a.Timestamp)
            .Select(a => new
            {
                a.Id,
                word = a.Keyword.Word,
                contactName = a.Keyword.Contact.Name,
                contactPhone = a.Keyword.Contact.Phone,
                a.Timestamp,
                a.UserLat,
                a.UserLng,
                a.IsResolved,
                a.IsSilent,
                clientAlertId = a.ClientAlertId,
                a.ResolvedAt
            })
            .ToListAsync();

        return Ok(alerts);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TriggerAlert([FromBody] CreateAlertRequest request)
    {
        var userId = GetUserId();

        // Idempotencia: si ya existe una alerta con el mismo ClientAlertId para este usuario, la retornamos
        if (!string.IsNullOrWhiteSpace(request.ClientAlertId))
        {
            var existingAlert = await db.AlertHistories
                .AsNoTracking()
                .Include(a => a.Keyword)
                .ThenInclude(k => k.Contact)
                .FirstOrDefaultAsync(a => a.UserId == userId && a.ClientAlertId == request.ClientAlertId);

            if (existingAlert is not null)
            {
                var existingContacts = await db.EmergencyContacts
                    .AsNoTracking()
                    .Where(c => c.UserId == userId)
                    .ToListAsync();

                var existingMapUrl = NotificationUrlHelper.BuildMapUrl(existingAlert.UserLat, existingAlert.UserLng);
                var existingContactMsg =
                    $"🚨 *SegurAPP - Alerta de emergencia*\n\nNecesito ayuda. Mi ubicación actual: {existingMapUrl}";

                return Ok(new
                {
                    alertId = existingAlert.Id,
                    clientAlertId = existingAlert.ClientAlertId,
                    isSilent = existingAlert.IsSilent,
                    contacts = existingContacts.Select(c => new
                    {
                        c.Id,
                        c.Name,
                        c.Phone,
                        c.Lat,
                        c.Lng,
                        whatsappUrl = NotificationUrlHelper.BuildWhatsAppUrl(c.Phone, existingContactMsg)
                    }).ToList(),
                    mapUrl = existingMapUrl,
                    triggeredAt = existingAlert.Timestamp,
                    isDuplicate = true
                });
            }
        }

        var normalized = KeywordWordNormalizer.Normalize(request.Word);
        if (string.IsNullOrEmpty(normalized))
            return BadRequest(new { message = "La palabra clave no puede estar vacía." });

        // Buscar la keyword para registrar el historial (mantiene el vínculo)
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
            UserLng = request.UserLng,
            IsResolved = false,
            IsSilent = request.IsSilent,
            ClientAlertId = request.ClientAlertId
        };

        db.AlertHistories.Add(alert);
        await db.SaveChangesAsync();

        // Notificar al dispositivo del usuario solo si NO es silencioso
        if (!request.IsSilent)
        {
            await NotifyUserDevicesAsync(
                userId,
                "Alerta activada",
                "Se registró tu ubicación y se notificó a tus contactos de emergencia.",
                new Dictionary<string, string>
                {
                    ["type"] = "alert_triggered",
                    ["alertId"] = alert.Id.ToString()
                });
        }

        // Obtener TODOS los contactos del usuario para notificación en lote
        var allContacts = await db.EmergencyContacts
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .ToListAsync();

        var mapUrl = NotificationUrlHelper.BuildMapUrl(request.UserLat, request.UserLng);
        var contactMessage =
            $"🚨 *SegurAPP - Alerta de emergencia*\n\nNecesito ayuda. Mi ubicación actual: {mapUrl}";

        var contactResults = allContacts.Select(contact => new
        {
            contact.Id,
            contact.Name,
            contact.Phone,
            contact.Lat,
            contact.Lng,
            whatsappUrl = NotificationUrlHelper.BuildWhatsAppUrl(contact.Phone, contactMessage)
        }).ToList();

        return Ok(new
        {
            alertId = alert.Id,
            clientAlertId = alert.ClientAlertId,
            isSilent = alert.IsSilent,
            contacts = contactResults,
            mapUrl,
            triggeredAt = alert.Timestamp
        });
    }

    /// <summary>
    /// Marca una alerta como resuelta (estoy a salvo) y devuelve enlace para avisar al contacto.
    /// </summary>
    [HttpPost("{id}/resolve")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResolveAlert(int id)
    {
        var userId = GetUserId();

        var alert = await db.AlertHistories
            .Include(a => a.Keyword)
            .ThenInclude(k => k.Contact)
            .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);

        if (alert is null)
            return NotFound(new { message = "Alerta no encontrada." });

        if (!alert.IsResolved)
        {
            alert.IsResolved = true;
            alert.ResolvedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        await NotifyUserDevicesAsync(
            userId,
            "Estás a salvo",
            "La alerta fue marcada como resuelta.",
            new Dictionary<string, string>
            {
                ["type"] = "alert_resolved",
                ["alertId"] = alert.Id.ToString()
            });

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
        var safeMessage =
            $"✅ *SegurAPP*\n\nHola, soy {user.Name}. Te aviso que ya estoy a salvo. Gracias por estar atento/a.";
        var whatsappUrl = NotificationUrlHelper.BuildWhatsAppUrl(alert.Keyword.Contact.Phone, safeMessage);

        var allContacts = await db.EmergencyContacts
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .ToListAsync();

        var safeContacts = allContacts.Select(c => new
        {
            c.Id,
            c.Name,
            c.Phone,
            whatsappUrl = NotificationUrlHelper.BuildWhatsAppUrl(c.Phone, safeMessage)
        }).ToList();

        return Ok(new
        {
            alertId = alert.Id,
            isResolved = alert.IsResolved,
            resolvedAt = alert.ResolvedAt,
            contact = new
            {
                alert.Keyword.Contact.Name,
                alert.Keyword.Contact.Phone
            },
            contacts = safeContacts,
            whatsappUrl
        });
    }

    /// <summary>
    /// Resuelve la alerta activa más reciente del usuario.
    /// </summary>
    [HttpPost("resolve-latest")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResolveLatestAlert()
    {
        var userId = GetUserId();

        var alertId = await db.AlertHistories
            .Where(a => a.UserId == userId && !a.IsResolved)
            .OrderByDescending(a => a.Timestamp)
            .Select(a => a.Id)
            .FirstOrDefaultAsync();

        if (alertId == 0)
            return NotFound(new { message = "No hay alertas activas para cerrar." });

        return await ResolveAlert(alertId);
    }

    private async Task NotifyUserDevicesAsync(
        int userId,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data = null)
    {
        var deviceTokens = await db.DeviceTokens
            .Where(d => d.UserId == userId)
            .Select(d => d.Token)
            .ToListAsync();

        foreach (var token in deviceTokens)
            await fcmService.SendAsync(token, title, body, data);
    }
}
