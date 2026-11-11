namespace SegurAppApi.Services;

public interface IUserService
{
    Task<object?> GetProfileAsync(int userId);
    Task<(bool Success, string? Error)> UpdateProfileAsync(int userId, string name, string phone, string? currentPassword, string? newPassword);
}
