using Area.Server.Features.Auth;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Area.Tests.Features.Auth;

public partial class OidcLoginTests
{
	private async Task<GoogleLogin> LoginWithGoogle(FakeGoogle.GoogleUser user, FakeGoogle.IdTokenTweaks? tweaks = null)
	{
		string verifier = SecretTokens.New();
		using HttpResponseMessage start = await _client.GetAsync(
			StartUrl(
				AuthApiFactory.WebCallback,
				SecretTokens.S256(
					verifier
				)
			)
		);
		Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);

		(string state, string code) = _factory.Google.Login(start.Headers.Location!, user, tweaks);
		HttpResponseMessage callback = await _client.GetAsync(CallbackUrl(state, code));
		Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
		Assert.StartsWith(AuthApiFactory.WebCallback + "?", callback.Headers.Location!.ToString());
		return new GoogleLogin(callback, verifier, state, code);
	}

	private async Task<string> ExchangeAsync(GoogleLogin login)
	{
		string code = ClientQuery(login.Callback)["code"].ToString();

		using HttpResponseMessage response = await _client.PostAsJsonAsync("/auth/oidc/exchange", new
		{
			code,
			codeVerifier = login.Verifier
		});

		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
	}

	private async Task<JsonElement> MeAsync(string bearer)
	{
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
		using HttpResponseMessage response = await _client.SendAsync(request);
		Assert.Equal(HttpStatusCode.OK, response.StatusCode);
		return await response.Content.ReadFromJsonAsync<JsonElement>();
	}

	private async Task RegisterAsync(string username, string email, bool confirm)
	{
		using HttpResponseMessage registered = await _client.PostAsJsonAsync("/auth/register", new
		{
			username,
			email,
			password = "correct horse battery"
		});

		Assert.Equal(HttpStatusCode.Created, registered.StatusCode);

		if (confirm)
		{
			using HttpResponseMessage confirmed = await _client.PostAsJsonAsync("/auth/confirm", new
			{
				token = _factory.Mailbox.LastTokenFor(email)
			});

			Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
		}
	}

	private static FakeGoogle.GoogleUser NewGoogleUser()
	{
		string id = Guid.NewGuid().ToString("N")[..12];
		return new FakeGoogle.GoogleUser($"sub-{id}", $"g{id}@gmail.com");
	}

	private static Dictionary<string, StringValues> ClientQuery(HttpResponseMessage callback) =>
		QueryHelpers.ParseQuery(callback.Headers.Location!.Query);

	private static string StartUrl(string redirectUri, string challenge) =>
		$"/auth/oidc/google/start?redirect_uri={Uri.EscapeDataString(redirectUri)}&code_challenge={challenge}";

	private static string CallbackUrl(string state, string code) =>
		$"/auth/oidc/google/callback?state={Uri.EscapeDataString(state)}&code={Uri.EscapeDataString(code)}";

	private sealed record GoogleLogin(HttpResponseMessage Callback, string Verifier, string State, string GoogleCode);
}
