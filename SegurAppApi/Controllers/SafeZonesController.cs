using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;
using SegurAppApi.DTOs;
using SegurAppApi.Entities;
using System.Security.Claims;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/safezones")]
[Authorize]
public class SafeZonesController(SegurAppDbContext db) : ControllerBase
{
    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    /// <summary>
    /// Obtiene todas las zonas seguras del usuario autenticado.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSafeZones()
    {
        var userId = GetUserId();

        var safeZones = await db.SafeZones
            .Where(z => z.UserId == userId)
            .OrderByDescending(z => z.CreatedAt)
            .Select(z => new
            {
                z.Id,
                z.Name,
                z.Address,
                z.StreetNumber,
                z.City,
                z.State,
                z.AdditionalReference,
                z.Latitude,
                z.Longitude,
                z.RadiusMeters,
                z.CreatedAt
            })
            .ToListAsync();

        return Ok(safeZones);
    }

    /// <summary>
    /// Obtiene el detalle de una zona segura específica.
    /// </summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSafeZoneById(int id)
    {
        var userId = GetUserId();

        var safeZone = await db.SafeZones
            .Where(z => z.Id == id && z.UserId == userId)
            .Select(z => new
            {
                z.Id,
                z.Name,
                z.Address,
                z.StreetNumber,
                z.City,
                z.State,
                z.AdditionalReference,
                z.Latitude,
                z.Longitude,
                z.RadiusMeters,
                z.CreatedAt
            })
            .FirstOrDefaultAsync();

        if (safeZone == null)
            return NotFound(new { message = "Zona segura no encontrada." });

        return Ok(safeZone);
    }

    /// <summary>
    /// Registra una nueva zona segura con coordenadas geográficas y radio de cobertura.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateSafeZone([FromBody] CreateSafeZoneRequest request)
    {
        var userId = GetUserId();

        if (request.Latitude == 0 && request.Longitude == 0)
        {
            return BadRequest(new { message = "Las coordenadas geográficas no pueden ser nulas o 0,0." });
        }

        var safeZone = new SafeZone
        {
            UserId = userId,
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            StreetNumber = string.IsNullOrWhiteSpace(request.StreetNumber) ? null : request.StreetNumber.Trim(),
            City = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim(),
            State = string.IsNullOrWhiteSpace(request.State) ? null : request.State.Trim(),
            AdditionalReference = string.IsNullOrWhiteSpace(request.AdditionalReference) ? null : request.AdditionalReference.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            RadiusMeters = request.RadiusMeters > 0 ? request.RadiusMeters : 100,
            CreatedAt = DateTime.UtcNow
        };

        db.SafeZones.Add(safeZone);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetSafeZoneById), new { id = safeZone.Id }, new
        {
            safeZone.Id,
            safeZone.Name,
            safeZone.Address,
            safeZone.StreetNumber,
            safeZone.City,
            safeZone.State,
            safeZone.AdditionalReference,
            safeZone.Latitude,
            safeZone.Longitude,
            safeZone.RadiusMeters,
            safeZone.CreatedAt
        });
    }

    /// <summary>
    /// Modifica los datos, dirección o radio de cobertura de una zona segura existente.
    /// </summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateSafeZone(int id, [FromBody] UpdateSafeZoneRequest request)
    {
        var userId = GetUserId();

        var safeZone = await db.SafeZones
            .FirstOrDefaultAsync(z => z.Id == id && z.UserId == userId);

        if (safeZone == null)
            return NotFound(new { message = "Zona segura no encontrada." });

        if (request.Latitude == 0 && request.Longitude == 0)
        {
            return BadRequest(new { message = "Las coordenadas geográficas no pueden ser 0,0." });
        }

        safeZone.Name = request.Name.Trim();
        safeZone.Address = request.Address.Trim();
        safeZone.StreetNumber = string.IsNullOrWhiteSpace(request.StreetNumber) ? null : request.StreetNumber.Trim();
        safeZone.City = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        safeZone.State = string.IsNullOrWhiteSpace(request.State) ? null : request.State.Trim();
        safeZone.AdditionalReference = string.IsNullOrWhiteSpace(request.AdditionalReference) ? null : request.AdditionalReference.Trim();
        safeZone.Latitude = request.Latitude;
        safeZone.Longitude = request.Longitude;
        safeZone.RadiusMeters = request.RadiusMeters > 0 ? request.RadiusMeters : 100;

        await db.SaveChangesAsync();

        return Ok(new
        {
            safeZone.Id,
            safeZone.Name,
            safeZone.Address,
            safeZone.StreetNumber,
            safeZone.City,
            safeZone.State,
            safeZone.AdditionalReference,
            safeZone.Latitude,
            safeZone.Longitude,
            safeZone.RadiusMeters,
            safeZone.CreatedAt
        });
    }

    /// <summary>
    /// Elimina una zona segura registrada por el usuario.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteSafeZone(int id)
    {
        var userId = GetUserId();

        var safeZone = await db.SafeZones
            .FirstOrDefaultAsync(z => z.Id == id && z.UserId == userId);

        if (safeZone == null)
            return NotFound(new { message = "Zona segura no encontrada." });

        db.SafeZones.Remove(safeZone);
        await db.SaveChangesAsync();

        return NoContent();
    }
}

