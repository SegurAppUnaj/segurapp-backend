using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;

namespace SegurAppApi.Services;

public class FcmService : IFcmService
{
    private readonly ILogger<FcmService> _logger;

    public FcmService(IConfiguration config, ILogger<FcmService> logger)
    {
        _logger = logger;

        if (FirebaseApp.DefaultInstance is null)
        {
            var credentialPath = config["Firebase:CredentialPath"]!;

            FirebaseApp.Create(new AppOptions
            {
                Credential = GoogleCredential.FromFile(credentialPath)
            });
        }
    }

    public async Task<bool> SendAsync(string token, string title, string body)
    {
        var message = new Message
        {
            Token = token,
            Notification = new Notification
            {
                Title = title,
                Body = body
            }
        };

        try
        {
            var result = await FirebaseMessaging.DefaultInstance.SendAsync(message);
            _logger.LogInformation("Notificación enviada. MessageId: {MessageId}", result);
            return true;
        }
        catch (FirebaseMessagingException ex)
        {
            _logger.LogError(ex, "Error al enviar notificación FCM al token {Token}", token);
            return false;
        }
    }
}
