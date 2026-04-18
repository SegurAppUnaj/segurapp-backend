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
public class DeviceTokenController : ControllerBase
{
    private readonly SegurAppDbContext _db;

    public DeviceTokenController(SegurAppDbContext db)
    {
        _db = db;
    }

    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    [HttpPost]
    public async Task<IActionResult> RegisterToken([FromBody] RegisterDeviceTokenRequest request)
    {
        var userId = GetUserId();

        var exists = await _db.DeviceTokens
            .AnyAsync(d => d.Token == request.Token && d.UserId == userId);

        if (exists)
            return Ok(new { message = "El token ya estaba registrado." });

        var deviceToken = new DeviceToken
        {
            UserId = userId,
            Token = request.Token,
            Platform = request.Platform.ToLower()
        };

        _db.DeviceTokens.Add(deviceToken);
        await _db.SaveChangesAsync();

        return StatusCode(201, new { message = "Token registrado correctamente.", deviceToken.Platform });
    }
}
