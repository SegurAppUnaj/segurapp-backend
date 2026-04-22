using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;
using SegurAppApi.DTOs;
using SegurAppApi.Entities;
using SegurAppApi.Helpers;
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
    ///         "word": "Ayuda",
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
    /// - La palabra es libre (por ejemplo Ayuda, Auxilio, Emergencia); no se distingue mayusculas al detectar duplicados ni al disparar alertas.
    ///
    /// Ejemplo de request:
    ///
    ///     POST /api/keywords
    ///     Authorization: Bearer {token}
    ///     {
    ///       "word": "Auxilio",
    ///       "contactId": 10
    ///     }
    ///
    /// Ejemplo de response (201):
    ///
    ///     {
    ///       "id": 20,
    ///       "word": "Auxilio",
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

        var normalized = KeywordWordNormalizer.Normalize(request.Word);
        if (string.IsNullOrEmpty(normalized))
            return BadRequest(new { message = "La palabra clave no puede estar vacía." });

        var count = await db.Keywords.CountAsync(k => k.UserId == userId);
        if (count >= 3)
            return BadRequest(new { message = "No podés tener más de 3 keywords." });

        var existingWords = await db.Keywords.AsNoTracking()
            .Where(k => k.UserId == userId)
            .Select(k => k.Word)
            .ToListAsync();
        if (existingWords.Exists(w => KeywordWordNormalizer.Normalize(w) == normalized))
            return BadRequest(new { message = "Ya tenés una palabra clave equivalente (misma frase, sin distinguir mayúsculas)." });

        var contactBelongsToUser = await db.EmergencyContacts
            .AnyAsync(c => c.Id == request.ContactId && c.UserId == userId);

        if (!contactBelongsToUser)
            return BadRequest(new { message = "El contacto no pertenece al usuario." });

        var keyword = new Keyword
        {
            UserId = userId,
            Word = request.Word.Trim(),
            ContactId = request.ContactId
        };

        db.Keywords.Add(keyword);
        await db.SaveChangesAsync();

        return StatusCode(201, new { keyword.Id, keyword.Word, keyword.ContactId });
    }

    /// <summary>
    /// Actualiza la palabra clave y/o el contacto asociado de una keyword existente.
    /// </summary>
    /// <remarks>
    /// La palabra puede ser cualquier texto personalizado (por ejemplo Emergencia, Ayuda). La coincidencia al disparar alertas no distingue mayusculas.
    ///
    /// Ejemplo de request:
    ///
    ///     PUT /api/keywords/20
    ///     Authorization: Bearer {token}
    ///     {
    ///       "word": "Emergencia",
    ///       "contactId": 10
    ///     }
    /// </remarks>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateKeyword(int id, [FromBody] CreateKeywordRequest request)
    {
        var userId = GetUserId();

        var normalized = KeywordWordNormalizer.Normalize(request.Word);
        if (string.IsNullOrEmpty(normalized))
            return BadRequest(new { message = "La palabra clave no puede estar vacía." });

        var keyword = await db.Keywords
            .FirstOrDefaultAsync(k => k.Id == id && k.UserId == userId);

        if (keyword is null)
            return NotFound(new { message = "Keyword no encontrada." });

        var otherWords = await db.Keywords
            .Where(k => k.UserId == userId && k.Id != id)
            .Select(k => k.Word)
            .ToListAsync();
        if (otherWords.Exists(w => KeywordWordNormalizer.Normalize(w) == normalized))
            return BadRequest(new { message = "Ya tenés otra palabra clave equivalente (misma frase, sin distinguir mayúsculas)." });

        var contactBelongsToUser = await db.EmergencyContacts
            .AnyAsync(c => c.Id == request.ContactId && c.UserId == userId);

        if (!contactBelongsToUser)
            return BadRequest(new { message = "El contacto no pertenece al usuario." });

        keyword.Word = request.Word.Trim();
        keyword.ContactId = request.ContactId;
        await db.SaveChangesAsync();

        return Ok(new { keyword.Id, keyword.Word, keyword.ContactId });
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
