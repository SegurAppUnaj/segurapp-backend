using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;
using SegurAppApi.DTOs;
using SegurAppApi.Entities;
using System.Security.Claims;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/keywords")]
[Authorize]
public class KeywordsController(SegurAppDbContext db) : ControllerBase
{
    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    /// <summary>
    /// Lista las keywords configuradas por el usuario autenticado.
    /// </summary>
    /// <remarks>
    /// Ejemplo de request:
    ///
    ///     GET /api/keywords
    ///     Authorization: Bearer {token}
    ///
    /// Ejemplo de response (200):
    ///
    ///     [
    ///       {
    ///         "id": 2,
    ///         "word": "auxilio",
    ///         "contactId": 10,
    ///         "contactName": "Maria Gomez"
    ///       }
    ///     ]
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetKeywords()
    {
        var userId = GetUserId();

        var keywords = await db.Keywords
            .Where(k => k.UserId == userId)
            .Select(k => new
            {
                k.Id,
                k.Word,
                k.ContactId,
                ContactName = k.Contact.Name
            })
            .ToListAsync();

        return Ok(keywords);
    }

    /// <summary>
    /// Crea una keyword asociada a un contacto de emergencia.
    /// </summary>
    /// <remarks>
    /// Reglas de negocio:
    /// - Maximo 3 keywords por usuario.
    /// - El contacto debe pertenecer al usuario autenticado.
    ///
    /// Ejemplo de request:
    ///
    ///     POST /api/keywords
    ///     Authorization: Bearer {token}
    ///     {
    ///       "word": "auxilio",
    ///       "contactId": 10
    ///     }
    ///
    /// Ejemplo de response (201):
    ///
    ///     {
    ///       "id": 20,
    ///       "word": "auxilio",
    ///       "contactId": 10
    ///     }
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateKeyword([FromBody] CreateKeywordRequest request)
    {
        var userId = GetUserId();

        var count = await db.Keywords.CountAsync(k => k.UserId == userId);
        if (count >= 3)
            return BadRequest(new { message = "No podés tener más de 3 keywords." });

        var contactBelongsToUser = await db.EmergencyContacts
            .AnyAsync(c => c.Id == request.ContactId && c.UserId == userId);

        if (!contactBelongsToUser)
            return BadRequest(new { message = "El contacto no pertenece al usuario." });

        var keyword = new Keyword
        {
            UserId = userId,
            Word = request.Word,
            ContactId = request.ContactId
        };

        db.Keywords.Add(keyword);
        await db.SaveChangesAsync();

        return StatusCode(201, new { keyword.Id, keyword.Word, keyword.ContactId });
    }

    /// <summary>
    /// Elimina una keyword del usuario autenticado.
    /// </summary>
    /// <remarks>
    /// Ejemplo de request:
    ///
    ///     DELETE /api/keywords/20
    ///     Authorization: Bearer {token}
    ///
    /// Ejemplo de response (204): sin contenido.
    /// </remarks>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteKeyword(int id)
    {
        var userId = GetUserId();

        var keyword = await db.Keywords
            .FirstOrDefaultAsync(k => k.Id == id && k.UserId == userId);

        if (keyword is null)
            return NotFound(new { message = "Keyword no encontrada." });

        db.Keywords.Remove(keyword);
        await db.SaveChangesAsync();

        return NoContent();
    }
}
