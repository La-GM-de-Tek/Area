using Area.Server.Infra;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Area.Server.Features.Auth.Oidc;

public sealed class OidcProviders
{
	public const string HttpClientName = "oidc";

	public sealed record OidcProvider(
		string Name,
		string ClientId,
		string ClientSecret,
		string Scope,
		IReadOnlyList<string> ExtraIssuers,
		IConfigurationManager<OpenIdConnectConfiguration> Metadata);

	private readonly Dictionary<string, OidcProvider> _byName;

	public OidcProviders(IEnumerable<OidcProvider> providers)
	{
		_byName = providers.ToDictionary(p => p.Name);
	}

	public OidcProvider? Find(string name) => _byName.GetValueOrDefault(name);

	public static OidcProviders FromConfiguration(IConfiguration config, IHttpClientFactory httpClients)
	{
		List<OidcProvider> providers = [];

		if (config["GOOGLE_CLIENT_ID"] is string { Length: > 0 } googleClientId)
		{
			providers.Add(Google(config, googleClientId, new HttpClientFactoryDocumentRetriever(httpClients)));
		}

		return new OidcProviders(providers);
	}

	private static OidcProvider Google(IConfiguration config, string clientId, IDocumentRetriever retriever)
	{
		return new OidcProvider(
			Name: "google",
			ClientId: clientId,
			ClientSecret: InfraServiceCollectionExtensions.Required(config, "GOOGLE_CLIENT_SECRET"),
			Scope: "openid email profile",
			ExtraIssuers: ["accounts.google.com"],
			Metadata: new ConfigurationManager<OpenIdConnectConfiguration>(
				"https://accounts.google.com/.well-known/openid-configuration",
				new OpenIdConnectConfigurationRetriever(),
				retriever));
	}

	private sealed class HttpClientFactoryDocumentRetriever : IDocumentRetriever
	{
		private readonly IHttpClientFactory _httpClients;

		public HttpClientFactoryDocumentRetriever(IHttpClientFactory httpClients)
		{
			_httpClients = httpClients;
		}

		public async Task<string> GetDocumentAsync(string address, CancellationToken cancel)
		{
			if (!address.StartsWith("https://", StringComparison.Ordinal))
			{
				throw new InvalidOperationException("OpenID Connect metadata must be fetched over HTTPS.");
			}

			using HttpClient http = _httpClients.CreateClient(HttpClientName);
			return await http.GetStringAsync(address, cancel);
		}
	}
}
