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
public class KeywordsController : ControllerBase
{
    private readonly SegurAppDbContext _db;

    public KeywordsController(SegurAppDbContext db)
    {
        _db = db;
    }

    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    [HttpGet]
    public async Task<IActionResult> GetKeywords()
    {
        var userId = GetUserId();

        var keywords = await _db.Keywords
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

    [HttpPost]
    public async Task<IActionResult> CreateKeyword([FromBody] CreateKeywordRequest request)
    {
        var userId = GetUserId();

        var count = await _db.Keywords.CountAsync(k => k.UserId == userId);
        if (count >= 3)
            return BadRequest(new { message = "No podés tener más de 3 keywords." });

        var contactBelongsToUser = await _db.EmergencyContacts
            .AnyAsync(c => c.Id == request.ContactId && c.UserId == userId);

        if (!contactBelongsToUser)
            return BadRequest(new { message = "El contacto no pertenece al usuario." });

        var keyword = new Keyword
        {
            UserId = userId,
            Word = request.Word,
            ContactId = request.ContactId
        };

        _db.Keywords.Add(keyword);
        await _db.SaveChangesAsync();

        return StatusCode(201, new { keyword.Id, keyword.Word, keyword.ContactId });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteKeyword(int id)
    {
        var userId = GetUserId();

        var keyword = await _db.Keywords
            .FirstOrDefaultAsync(k => k.Id == id && k.UserId == userId);

        if (keyword is null)
            return NotFound(new { message = "Keyword no encontrada." });

        _db.Keywords.Remove(keyword);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}
