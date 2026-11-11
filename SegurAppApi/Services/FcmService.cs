using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using SegurAppApi.Helpers;

namespace SegurAppApi.Services;

public class FcmService : IFcmService
{
    private const string AndroidChannelId = "segurapp-alerts";
    private readonly ILogger<FcmService> _logger;

    public FcmService(IConfiguration config, ILogger<FcmService> logger)
    {
        _logger = logger;

        if (FirebaseApp.DefaultInstance is not null)
            return;

        var credential = FirebaseCredentialHelper.TryLoad(config)
            ?? throw new InvalidOperationException(
                "FCM configurado pero no se encontraron credenciales Firebase (archivo o Firebase:CredentialsJson).");

        FirebaseApp.Create(new AppOptions { Credential = credential });
    }

    public async Task<bool> SendAsync(
        string token,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data = null)
    {
        var payload = data is null
            ? new Dictionary<string, string>()
            : new Dictionary<string, string>(data);

        payload["title"] = title;
        payload["body"] = body;

        var message = new Message
        {
            Token = token,
            Notification = new Notification
            {
                Title = title,
                Body = body
            },
            Data = payload,
            Android = new AndroidConfig
            {
                Priority = Priority.High,
                Notification = new AndroidNotification
                {
                    ChannelId = AndroidChannelId,
                    DefaultSound = true
                }
            },
            Apns = new ApnsConfig
            {
                Aps = new Aps
                {
                    Sound = "default",
                    ContentAvailable = true
                }
            }
        };

        try
        {
            var result = await FirebaseMessaging.DefaultInstance.SendAsync(message);
            _logger.LogInformation("Notificación FCM enviada. MessageId: {MessageId}", result);
            return true;
        }
        catch (FirebaseMessagingException ex) when (
            ex.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument)
        {
            _logger.LogWarning(ex, "Token FCM inválido o expirado: {Token}", token);
            return false;
        }
        catch (FirebaseMessagingException ex)
        {
            _logger.LogError(ex, "Error al enviar notificación FCM al token {Token}", token);
            return false;
        }
    }
}
