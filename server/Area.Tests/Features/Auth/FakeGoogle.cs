using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace Area.Tests.Features.Auth;

public sealed class FakeGoogle : HttpMessageHandler
{
	public const string Issuer = "https://accounts.google.com";

	private const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
	private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
	private const string RevocationEndpoint = "https://oauth2.googleapis.com/revoke";
	private const string JwksUri = "https://www.googleapis.com/oauth2/v3/certs";

	public sealed record GoogleUser(string Subject, string Email, bool EmailVerified = true);

	public sealed record IdTokenTweaks(string? Nonce = null, string? Audience = null, bool SignWithUnknownKey = false);

	private readonly string _clientId;
	private readonly string _clientSecret;

	private readonly RsaSecurityKey _key = new RsaSecurityKey(RSA.Create(2048))
	{
		KeyId = "fake-google-key"
	};

	private readonly ConcurrentDictionary<string, Grant> _grants = new ConcurrentDictionary<string, Grant>();

	private readonly ConcurrentDictionary<string, ConnectionGrant> _connectionGrants =
		new ConcurrentDictionary<string, ConnectionGrant>();

	private readonly ConcurrentDictionary<string, bool> _refreshTokens = new ConcurrentDictionary<string, bool>();

	private int _issued;

	/// <summary>Tokens received on the revocation endpoint.</summary>
	public ConcurrentQueue<string> Revoked { get; } = new ConcurrentQueue<string>();

	public FakeGoogle(string clientId, string clientSecret)
	{
		_clientId = clientId;
		_clientSecret = clientSecret;
	}

	public (string State, string Code) Login(Uri authorizationRequest, GoogleUser user, IdTokenTweaks? tweaks = null)
	{
		Assert.Equal(AuthorizationEndpoint, authorizationRequest.GetLeftPart(UriPartial.Path));
		Dictionary<string, StringValues> query = QueryHelpers.ParseQuery(authorizationRequest.Query);
		Assert.Equal(_clientId, query["client_id"]);
		Assert.Equal("code", query["response_type"]);
		Assert.Equal("S256", query["code_challenge_method"]);
		Assert.Contains("openid", query["scope"].ToString().Split(' '));

		string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
		_grants[code] = new Grant(
			user, query["nonce"]!, query["code_challenge"]!, query["redirect_uri"]!, tweaks ?? new IdTokenTweaks());
		return (query["state"]!, code);
	}

	/// <summary>
	/// The user consents to a service connection (no OpenID Connect). <paramref name="grantedScopes"/> null grants
	/// every scope asked.
	/// </summary>
	public (string State, string Code) AuthorizeConnection(Uri authorizationRequest, string[]? grantedScopes = null)
	{
		Assert.Equal(AuthorizationEndpoint, authorizationRequest.GetLeftPart(UriPartial.Path));
		Dictionary<string, StringValues> query = QueryHelpers.ParseQuery(authorizationRequest.Query);
		Assert.Equal(_clientId, query["client_id"]);
		Assert.Equal("code", query["response_type"]);
		Assert.Equal("S256", query["code_challenge_method"]);

		string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
		_connectionGrants[code] = new ConnectionGrant(
			query["code_challenge"]!,
			query["redirect_uri"]!,
			grantedScopes ?? query["scope"].ToString().Split(' '));
		return (query["state"]!, code);
	}

	/// <summary>The user removes the app's access from their Google account.</summary>
	public void RevokeOnGoogleSide(string refreshToken) => _refreshTokens.TryRemove(refreshToken, out _);

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
	{
		string url = request.RequestUri!.GetLeftPart(UriPartial.Path);

		return url switch
		{
			"https://accounts.google.com/.well-known/openid-configuration" => Json(Discovery()),
			JwksUri => Json(new
			{
				keys = new[] { PublicJwk(_key) }
			}),
			TokenEndpoint when request.Method == HttpMethod.Post => await TokenAsync(request, ct),
			RevocationEndpoint when request.Method == HttpMethod.Post => await RevokeAsync(request, ct),
			_ => new HttpResponseMessage(HttpStatusCode.NotFound),
		};
	}

	private static Dictionary<string, object> Discovery()
	{
		return new Dictionary<string, object>()
		{
			["issuer"] = Issuer,
			["authorization_endpoint"] = AuthorizationEndpoint,
			["token_endpoint"] = TokenEndpoint,
			["jwks_uri"] = JwksUri,
			["id_token_signing_alg_values_supported"] = new[] { "RS256" },
		};
	}

	private async Task<HttpResponseMessage> TokenAsync(HttpRequestMessage request, CancellationToken ct)
	{
		Dictionary<string, StringValues> form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));

		if (form["client_id"] != _clientId || form["client_secret"] != _clientSecret)
		{
			return Json(new
			{
				error = "invalid_client"
			}, HttpStatusCode.Unauthorized);
		}

		if (form["grant_type"] == "refresh_token")
		{
			return _refreshTokens.ContainsKey(form["refresh_token"].ToString())
				? Json(new
				{
					access_token = $"gmail-access-{Interlocked.Increment(ref _issued)}",
					token_type = "Bearer",
					expires_in = 3599,
				})
				: Json(new
				{
					error = "invalid_grant"
				}, HttpStatusCode.BadRequest);
		}

		if (RedeemConnection(form) is ConnectionGrant connection)
		{
			int n = Interlocked.Increment(ref _issued);
			string refreshToken = $"gmail-refresh-{n}";
			_refreshTokens[refreshToken] = true;
			return Json(new
			{
				access_token = $"gmail-access-{n}",
				refresh_token = refreshToken,
				token_type = "Bearer",
				expires_in = 3599,
				scope = string.Join(' ', connection.Scopes),
			});
		}

		if (Redeem(form) is not Grant grant)
		{
			return Json(new
			{
				error = "invalid_grant"
			}, HttpStatusCode.BadRequest);
		}

		return Json(new
		{
			access_token = "fake-access-token",
			token_type = "Bearer",
			expires_in = 3599,
			id_token = IdToken(grant),
		});
	}

	private Grant? Redeem(Dictionary<string, StringValues> form)
	{
		if (form["grant_type"] != "authorization_code" ||
			form["client_id"] != _clientId ||
			form["client_secret"] != _clientSecret ||
			!_grants.TryRemove(form["code"].ToString(), out Grant? grant) ||
			form["redirect_uri"] != grant.RedirectUri)
		{
			return null;
		}

		byte[] verifier = Encoding.ASCII.GetBytes(form["code_verifier"].ToString());
		return Base64UrlEncoder.Encode(SHA256.HashData(verifier)) == grant.CodeChallenge ? grant : null;
	}

	private ConnectionGrant? RedeemConnection(Dictionary<string, StringValues> form)
	{
		if (form["grant_type"] != "authorization_code" ||
			!_connectionGrants.TryRemove(form["code"].ToString(), out ConnectionGrant? grant) ||
			form["redirect_uri"] != grant.RedirectUri)
		{
			return null;
		}

		byte[] verifier = Encoding.ASCII.GetBytes(form["code_verifier"].ToString());
		return Base64UrlEncoder.Encode(SHA256.HashData(verifier)) == grant.CodeChallenge ? grant : null;
	}

	private async Task<HttpResponseMessage> RevokeAsync(HttpRequestMessage request, CancellationToken ct)
	{
		Dictionary<string, StringValues> form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
		string token = form["token"].ToString();
		Revoked.Enqueue(token);
		_refreshTokens.TryRemove(token, out _);
		return new HttpResponseMessage(HttpStatusCode.OK);
	}

	private string IdToken(Grant grant)
	{
		IdTokenTweaks tweaks = grant.Tweaks;

		RsaSecurityKey signingKey = tweaks.SignWithUnknownKey
			? new RsaSecurityKey(RSA.Create(2048))
			{
				KeyId = "fake-google-key"
			}
			: _key;

		return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor()
		{
			Issuer = Issuer,
			Audience = tweaks.Audience ?? _clientId,
			Expires = DateTime.UtcNow.AddMinutes(5),
			Claims = new Dictionary<string, object>()
			{
				["sub"] = grant.User.Subject,
				["email"] = grant.User.Email,
				["email_verified"] = grant.User.EmailVerified,
				["nonce"] = tweaks.Nonce ?? grant.Nonce,
			},
			SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256),
		});
	}

	private static object PublicJwk(RsaSecurityKey key)
	{
		RSAParameters parameters = key.Rsa.ExportParameters(false);

		return new
		{
			kty = "RSA",
			use = "sig",
			alg = "RS256",
			kid = key.KeyId,
			n = Base64UrlEncoder.Encode(parameters.Modulus),
			e = Base64UrlEncoder.Encode(parameters.Exponent),
		};
	}

	private static HttpResponseMessage Json<T>(T body, HttpStatusCode status = HttpStatusCode.OK) =>
		new HttpResponseMessage(status)
		{
			Content = JsonContent.Create(body)
		};

	private sealed record ConnectionGrant(string CodeChallenge, string RedirectUri, string[] Scopes);

	private sealed record Grant(
			GoogleUser User, string Nonce, string CodeChallenge, string RedirectUri, IdTokenTweaks Tweaks);
}
