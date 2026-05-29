namespace SegurAppApi.Services;

public interface IAuthService
{
    Task<string?> AuthenticateAsync(string email, string password);
    Task<bool> RegisterAsync(string name, string email, string phone, string password);
    Task<string?> CreatePasswordResetTokenAsync(string email);
    Task<bool> ResetPasswordAsync(string email, string resetToken, string newPassword);
}
