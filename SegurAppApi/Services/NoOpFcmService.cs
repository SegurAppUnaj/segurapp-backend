namespace SegurAppApi.Services;

public class NoOpFcmService(ILogger<NoOpFcmService> logger) : IFcmService
{
    public Task<bool> SendAsync(
        string token,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data = null)
    {
        logger.LogWarning("FCM no configurado: se omitió el envío de notificación.");
        return Task.FromResult(false);
    }
}
