using Google.Apis.Auth.OAuth2;

namespace SegurAppApi.Helpers;

public static class FirebaseCredentialHelper
{
    public static GoogleCredential? TryLoad(IConfiguration config)
    {
        var json = config["Firebase:CredentialsJson"];
        if (!string.IsNullOrWhiteSpace(json))
            return GoogleCredential.FromJson(json);

        var path = config["Firebase:CredentialPath"];
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            return GoogleCredential.FromFile(path);

        return null;
    }
}
