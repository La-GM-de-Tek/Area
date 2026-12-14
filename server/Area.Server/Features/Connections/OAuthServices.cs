using Area.Server.Infra;

namespace Area.Server.Features.Connections;

/// <summary>
/// The OAuth2 settings of each service a user can connect. The name is the connector id (<c>gmail</c>).
/// A service whose client id is not set is absent: connecting it answers 404.
/// </summary>
public sealed class OAuthServices
{
    public sealed record OAuthService(
        string Name,
        string ClientId,
        string ClientSecret,
        string AuthorizationEndpoint,
        string TokenEndpoint,
        string? RevocationEndpoint,
        IReadOnlyList<string> Scopes,
        IReadOnlyDictionary<string, string> ExtraAuthorizationParameters);

    public const string GoogleAuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    public const string GoogleTokenEndpoint = "https://oauth2.googleapis.com/token";
    public const string GoogleRevocationEndpoint = "https://oauth2.googleapis.com/revoke";

    public const string GmailReadonlyScope = "https://www.googleapis.com/auth/gmail.readonly";
    public const string GmailSendScope = "https://www.googleapis.com/auth/gmail.send";

    private readonly Dictionary<string, OAuthService> _byName;

    public OAuthServices(IEnumerable<OAuthService> services)
    {
        _byName = services.ToDictionary(s => s.Name, StringComparer.Ordinal);
    }

    public OAuthService? Find(string name) => _byName.GetValueOrDefault(name);

    public static OAuthServices FromConfiguration(IConfiguration config)
    {
        List<OAuthService> services = [];

        // Same Google client as the OpenID Connect login: its console must also allow
        // {ServerPublicUrl}/connections/gmail/callback as a redirect URI, and enable the Gmail API.
        if (config["GOOGLE_CLIENT_ID"] is { Length: > 0 } googleClientId)
        {
            services.Add(new OAuthService(
                Name: "gmail",
                ClientId: googleClientId,
                ClientSecret: InfraServiceCollectionExtensions.Required(config, "GOOGLE_CLIENT_SECRET"),
                AuthorizationEndpoint: GoogleAuthorizationEndpoint,
                TokenEndpoint: GoogleTokenEndpoint,
                RevocationEndpoint: GoogleRevocationEndpoint,
                Scopes: [GmailReadonlyScope, GmailSendScope],
                ExtraAuthorizationParameters: new Dictionary<string, string>
                {
                    // A refresh token, so hooks keep working once the access token expires (1 hour).
                    ["access_type"] = "offline",
                    // Google only sends the refresh token on consent: ask for it every time.
                    ["prompt"] = "consent",
                }));
        }

        return new OAuthServices(services);
    }
}
