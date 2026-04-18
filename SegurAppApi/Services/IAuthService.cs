namespace SegurAppApi.Services;

public interface IAuthService
{
    Task<string?> AuthenticateAsync(string email, string password);
    Task<bool> RegisterAsync(string name, string email, string phone, string password);
}
