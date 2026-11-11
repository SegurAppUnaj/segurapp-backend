using Microsoft.EntityFrameworkCore;
using SegurAppApi.Data;

namespace SegurAppApi.Services;

public class UserService(SegurAppDbContext db) : IUserService
{
    public async Task<object?> GetProfileAsync(int userId)
    {
        return await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.Name, u.Email, u.Phone })
            .FirstOrDefaultAsync();
    }

    public async Task<(bool Success, string? Error)> UpdateProfileAsync(
        int userId, string name, string phone, string? currentPassword, string? newPassword)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
            return (false, "Usuario no encontrado.");

        if (!string.IsNullOrEmpty(newPassword))
        {
            if (string.IsNullOrEmpty(currentPassword))
                return (false, "Debés ingresar tu contraseña actual para cambiarla.");

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, user.PasswordHash))
                return (false, "La contraseña actual no es correcta.");

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        }

        user.Name = name.Trim();
        user.Phone = phone.Trim();
        await db.SaveChangesAsync();
        return (true, null);
    }
}
