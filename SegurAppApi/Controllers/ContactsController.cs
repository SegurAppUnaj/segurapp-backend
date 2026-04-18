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
public class ContactsController : ControllerBase
{
    private readonly SegurAppDbContext _db;

    public ContactsController(SegurAppDbContext db)
    {
        _db = db;
    }

    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    [HttpGet]
    public async Task<IActionResult> GetContacts()
    {
        var userId = GetUserId();

        var contacts = await _db.EmergencyContacts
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

    [HttpPost]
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

        _db.EmergencyContacts.Add(contact);
        await _db.SaveChangesAsync();

        return StatusCode(201, new { contact.Id, contact.Name, contact.Phone, contact.Lat, contact.Lng });
    }
}
