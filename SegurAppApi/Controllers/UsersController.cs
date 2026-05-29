using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SegurAppApi.DTOs;
using SegurAppApi.Services;
using System.Security.Claims;

namespace SegurAppApi.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController(IUserService userService) : ControllerBase
{
    private int GetUserId() =>
        int.Parse(User.FindFirstValue("userId")!);

    [HttpGet("me")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetProfile()
    {
        var profile = await userService.GetProfileAsync(GetUserId());
        if (profile is null)
            return NotFound(new { message = "Usuario no encontrado." });

        return Ok(profile);
    }

    [HttpPut("me")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        var (success, error) = await userService.UpdateProfileAsync(
            GetUserId(),
            request.Name,
            request.Phone,
            request.CurrentPassword,
            request.NewPassword);

        if (!success)
            return BadRequest(new { message = error });

        var profile = await userService.GetProfileAsync(GetUserId());
        return Ok(profile);
    }
}
