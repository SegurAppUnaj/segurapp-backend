namespace SegurAppApi.Services;

public interface IFcmService
{
    Task<bool> SendAsync(
        string token,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data = null);
}
