using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SegurAppApi.Data;
using SegurAppApi.Entities;

namespace SegurAppApi.Services;

public class AuthService : IAuthService
{
    private readonly SegurAppDbContext _db;
    private readonly IConfiguration _config;

    public AuthService(SegurAppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    public async Task<bool> RegisterAsync(string name, string email, string phone, string password)
    {
        if (await _db.Users.AnyAsync(u => u.Email == email))
            return false;

        var user = new User
        {
            Name = name,
            Email = email,
            Phone = phone,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password)
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<string?> AuthenticateAsync(string email, string password)
    {
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return null;

        return GenerateToken(user.Id);
    }

    private string GenerateToken(int userId)
    {
        var jwtSection = _config.GetSection("Jwt");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSection["Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim("userId", userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: jwtSection["Issuer"],
            audience: jwtSection["Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(int.Parse(jwtSection["ExpiresInMinutes"]!)),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<string?> CreatePasswordResetTokenAsync(string email)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim());
        if (user is null)
            return null;

        var token = Convert.ToHexString(Guid.NewGuid().ToByteArray())[..32].ToLowerInvariant();

        _db.PasswordResetTokens.Add(new Entities.PasswordResetToken
        {
            UserId = user.Id,
            Token = token,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            Used = false
        });
        await _db.SaveChangesAsync();
        return token;
    }

    public async Task<bool> ResetPasswordAsync(string email, string resetToken, string newPassword)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim());
        if (user is null)
            return false;

        var reset = await _db.PasswordResetTokens
            .Where(p => p.UserId == user.Id && p.Token == resetToken.Trim() && !p.Used && p.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(p => p.Id)
            .FirstOrDefaultAsync();

        if (reset is null)
            return false;

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        reset.Used = true;
        await _db.SaveChangesAsync();
        return true;
    }
}
