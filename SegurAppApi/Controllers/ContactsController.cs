using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;
using SegurAppApi.DTOs;
using SegurAppApi.Entities;
using System.Security.Claims;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/contacts")]
[Authorize]
public class ContactsController(SegurAppDbContext db) : ControllerBase
{
    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    /// <summary>
    /// Obtiene los contactos de emergencia del usuario autenticado.
    /// </summary>
    /// <remarks>
    /// Ejemplo de request:
    ///
    ///     GET /api/contacts
    ///     Authorization: Bearer {token}
    ///
    /// Ejemplo de response (200):
    ///
    ///     [
    ///       {
    ///         "id": 1,
    ///         "name": "Maria Gomez",
    ///         "phone": "+5491166677788",
    ///         "lat": -34.6037,
    ///         "lng": -58.3816
    ///       }
    ///     ]
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetContacts()
    {
        var userId = GetUserId();

        var contacts = await db.EmergencyContacts
            .Where(c => c.UserId == userId)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Phone,
                c.Lat,
                c.Lng
            })
            .ToListAsync();

        return Ok(contacts);
    }

    /// <summary>
    /// Crea un nuevo contacto de emergencia para el usuario autenticado.
    /// </summary>
    /// <remarks>
    /// Ejemplo de request:
    ///
    ///     POST /api/contacts
    ///     Authorization: Bearer {token}
    ///     {
    ///       "name": "Maria Gomez",
    ///       "phone": "+5491166677788",
    ///       "lat": -34.6037,
    ///       "lng": -58.3816
    ///     }
    ///
    /// Ejemplo de response (201):
    ///
    ///     {
    ///       "id": 10,
    ///       "name": "Maria Gomez",
    ///       "phone": "+5491166677788",
    ///       "lat": -34.6037,
    ///       "lng": -58.3816
    ///     }
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateContact([FromBody] CreateContactRequest request)
    {
        var userId = GetUserId();

        var contact = new EmergencyContact
        {
            UserId = userId,
            Name = request.Name,
            Phone = request.Phone,
            Lat = request.Lat,
            Lng = request.Lng
        };

        db.EmergencyContacts.Add(contact);
        await db.SaveChangesAsync();

        return StatusCode(201, new { contact.Id, contact.Name, contact.Phone, contact.Lat, contact.Lng });
    }

    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateContact(int id, [FromBody] CreateContactRequest request)
    {
        var userId = GetUserId();

        var contact = await db.EmergencyContacts
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);

        if (contact is null)
            return NotFound(new { message = "Contacto no encontrado." });

        contact.Name = request.Name;
        contact.Phone = request.Phone;
        contact.Lat = request.Lat;
        contact.Lng = request.Lng;
        await db.SaveChangesAsync();

        return Ok(new { contact.Id, contact.Name, contact.Phone, contact.Lat, contact.Lng });
    }

    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteContact(int id)
    {
        var userId = GetUserId();

        var contact = await db.EmergencyContacts
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);

        if (contact is null)
            return NotFound(new { message = "Contacto no encontrado." });

        var hasKeywords = await db.Keywords.AnyAsync(k => k.ContactId == id && k.UserId == userId);
        if (hasKeywords)
            return BadRequest(new { message = "No podés eliminar un contacto que tiene palabras clave asignadas. Eliminá las palabras primero." });

        db.EmergencyContacts.Remove(contact);
        await db.SaveChangesAsync();

        return NoContent();
    }
}
