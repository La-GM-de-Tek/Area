using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Area.Server.Features.Auth.Oidc;

public sealed class OidcClient
{
	public sealed record ExternalIdentity(string Provider, string Subject, string? Email, bool EmailVerified);

	private readonly IHttpClientFactory _httpClients;
	private readonly ILogger<OidcClient> _logger;

	public OidcClient(IHttpClientFactory httpClients, ILogger<OidcClient> logger)
	{
		_httpClients = httpClients;
		_logger = logger;
	}

	public async Task<string?> ExchangeCodeAsync(
		OidcProviders.OidcProvider provider,
		string code,
		string redirectUri,
		string codeVerifier,
		CancellationToken ct)
	{
		OpenIdConnectConfiguration metadata = await provider.Metadata.GetConfigurationAsync(ct);
		using HttpClient http = _httpClients.CreateClient(OidcProviders.HttpClientName);

		using FormUrlEncodedContent form = new FormUrlEncodedContent(new Dictionary<string, string>()
		{
			["grant_type"] = "authorization_code",
			["code"] = code,
			["redirect_uri"] = redirectUri,
			["client_id"] = provider.ClientId,
			["client_secret"] = provider.ClientSecret,
			["code_verifier"] = codeVerifier,
		});

		using HttpResponseMessage response = await http.PostAsync(metadata.TokenEndpoint, form, ct);

		if (!response.IsSuccessStatusCode)
		{
			_logger.LogWarning(
				"Token endpoint of {Provider} answered {Status}", provider.Name, (int)response.StatusCode);
			return null;
		}

		try
		{
			TokenResponse? tokens = await response.Content.ReadFromJsonAsync<TokenResponse>(ct);
			return tokens?.IdToken;
		}
		catch (JsonException)
		{
			_logger.LogWarning("Token endpoint of {Provider} answered an unreadable body", provider.Name);
			return null;
		}
	}

	public async Task<ExternalIdentity?> ValidateIdTokenAsync(
		OidcProviders.OidcProvider provider, string idToken, string expectedNonce, CancellationToken ct)
	{
		JsonWebTokenHandler handler = new JsonWebTokenHandler();

		for (int attempt = 0; attempt < 2; attempt++)
		{
			OpenIdConnectConfiguration metadata = await provider.Metadata.GetConfigurationAsync(ct);
			TokenValidationResult result =
			await handler.ValidateTokenAsync(idToken, ValidationParameters(provider, metadata));

			if (result.IsValid)
			{
				return ReadIdentity(provider, (JsonWebToken)result.SecurityToken, expectedNonce);
			}

			if (attempt == 0 && result.Exception is SecurityTokenSignatureKeyNotFoundException)
			{
				provider.Metadata.RequestRefresh();
				continue;
			}

			_logger.LogWarning(
				"Rejected ID token from {Provider}: {Reason}", provider.Name, result.Exception?.GetType().Name);
			return null;
		}

		return null;
	}

	private static TokenValidationParameters ValidationParameters(
		OidcProviders.OidcProvider provider, OpenIdConnectConfiguration metadata)
	{
		return new TokenValidationParameters()
		{
			ValidIssuers = [metadata.Issuer, .. provider.ExtraIssuers],
			ValidAudience = provider.ClientId,
			IssuerSigningKeys = metadata.SigningKeys,
			RequireSignedTokens = true,
			RequireExpirationTime = true,
			ValidateIssuerSigningKey = true,
		};
	}

	private ExternalIdentity? ReadIdentity(
		OidcProviders.OidcProvider provider, JsonWebToken token, string expectedNonce)
	{
		if (!token.TryGetPayloadValue<string>("nonce", out string? nonce) ||
			!SecretTokens.FixedTimeEquals(nonce, expectedNonce))
		{
			_logger.LogWarning("Rejected ID token from {Provider}: wrong nonce", provider.Name);
			return null;
		}

		if (string.IsNullOrEmpty(token.Subject))
		{
			_logger.LogWarning("Rejected ID token from {Provider}: no subject", provider.Name);
			return null;
		}

		token.TryGetPayloadValue<string>("email", out string? email);
		bool verified = token.TryGetPayloadValue<object>("email_verified", out object? raw) && raw switch
		{
			bool b => b,
			string s => bool.TryParse(s, out bool b) && b,
			_ => false,
		};
		return new ExternalIdentity(provider.Name, token.Subject, email, verified);
	}

	private sealed record TokenResponse([property: JsonPropertyName("id_token")] string? IdToken);
}
