using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;
using SegurAppApi.DTOs;
using SegurAppApi.Entities;
using SegurAppApi.Services;
using System.Security.Claims;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/alerts")]
[Authorize]
public class AlertsController : ControllerBase
{
    private readonly SegurAppDbContext _db;
    private readonly IFcmService _fcmService;

    public AlertsController(SegurAppDbContext db, IFcmService fcmService)
    {
        _db = db;
        _fcmService = fcmService;
    }

    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    [HttpPost]
    public async Task<IActionResult> TriggerAlert([FromBody] CreateAlertRequest request)
    {
        var userId = GetUserId();

        var keyword = await _db.Keywords
            .Include(k => k.Contact)
            .FirstOrDefaultAsync(k => k.UserId == userId && k.Word == request.Word);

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

        _db.AlertHistories.Add(alert);
        await _db.SaveChangesAsync();

        var deviceTokens = await _db.DeviceTokens
            .Where(d => d.UserId == userId)
            .Select(d => d.Token)
            .ToListAsync();

        foreach (var token in deviceTokens)
            await _fcmService.SendAsync(token, "Alerta activada", "Alerta activada - ubicación enviada");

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
