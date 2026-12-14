using Area.Server.Features.Auth;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using System.Net;
using System.Net.Http.Json;

namespace Area.Tests.Features.Auth;

public partial class OidcLoginTests
{
	[Theory]
	[InlineData("http://localhost:8081/auth/callback/")]
	[InlineData("http://localhost:8081/auth/callbackx")]
	[InlineData("http://localhost:8081/auth/callback?next=/admin")]
	[InlineData("http://localhost:8082/auth/callback")]
	[InlineData("https://localhost:8081/auth/callback")]
	[InlineData("http://LOCALHOST:8081/auth/callback")]
	[InlineData("http://localhost:8081.evil.example/auth/callback")]
	public async Task Start_refuses_a_redirect_uri_close_to_an_allowed_one(string redirectUri)
	{
		string challenge = SecretTokens.S256(SecretTokens.New());
		using HttpResponseMessage response = await _client.GetAsync(StartUrl(redirectUri, challenge));

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		Assert.Null(response.Headers.Location);
	}

	[Fact]
	public async Task Start_refuses_a_missing_code_challenge_and_an_unknown_provider()
	{
		using HttpResponseMessage noChallenge = await _client.GetAsync(
			$"/auth/oidc/google/start?redirect_uri={Uri.EscapeDataString(
					AuthApiFactory.WebCallback
				)}"
		);
		Assert.Equal(HttpStatusCode.BadRequest, noChallenge.StatusCode);

		using HttpResponseMessage unknown = await _client.GetAsync(
			StartUrl(
				AuthApiFactory.WebCallback,
				SecretTokens.S256(
					"x"
				)
			).Replace(
				"google",
				"github"
			)
		);
		Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
	}

	[Fact]
	public async Task A_replayed_callback_is_refused()
	{
		GoogleLogin login = await LoginWithGoogle(NewGoogleUser());
		Assert.Equal(HttpStatusCode.Redirect, login.Callback.StatusCode);

		using HttpResponseMessage replay = await _client.GetAsync(CallbackUrl(login.State, login.GoogleCode));
		Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
		Assert.Null(replay.Headers.Location);
	}

	[Fact]
	public async Task An_unsolicited_callback_is_refused()
	{
		using HttpResponseMessage response = await _client.GetAsync(CallbackUrl(SecretTokens.New(), "some-code"));
		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		Assert.Null(response.Headers.Location);
	}

	[Fact]
	public async Task A_callback_after_ten_minutes_is_refused()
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
		(string state, string code) = _factory.Google.Login(start.Headers.Location!, NewGoogleUser());

		_factory.Clock.Advance(TimeSpan.FromMinutes(11));
		using HttpResponseMessage callback = await _client.GetAsync(CallbackUrl(state, code));
		Assert.Equal(HttpStatusCode.BadRequest, callback.StatusCode);
	}

	[Fact]
	public async Task A_refusal_at_Google_comes_back_to_the_client_as_an_error()
	{
		using HttpResponseMessage start = await _client.GetAsync(
			StartUrl(
				AuthApiFactory.WebCallback,
				SecretTokens.S256(
					SecretTokens.New()
				)
			)
		);
		string state = QueryHelpers.ParseQuery(start.Headers.Location!.Query)["state"].ToString();

		using HttpResponseMessage callback = await _client.GetAsync(
			$"/auth/oidc/google/callback?state={Uri.EscapeDataString(
					state
				)}&error=access_denied"
		);
		Assert.Equal("access_denied", ClientQuery(callback)["error"]);
	}

	[Theory]
	[MemberData(nameof(BadIdTokens))]
	public async Task A_bad_ID_token_does_not_log_anyone_in(FakeGoogle.IdTokenTweaks tweaks)
	{
		GoogleLogin login = await LoginWithGoogle(NewGoogleUser(), tweaks);

		Dictionary<string, StringValues> query = ClientQuery(login.Callback);
		Assert.Equal("login_failed", query["error"]);
		Assert.False(query.ContainsKey("code"));
	}

	[Fact]
	public async Task A_login_code_needs_the_client_verifier_and_works_once()
	{
		GoogleLogin login = await LoginWithGoogle(NewGoogleUser());
		string code = ClientQuery(login.Callback)["code"].ToString();

		using HttpResponseMessage stolen = await _client.PostAsJsonAsync("/auth/oidc/exchange", new
		{
			code,
			codeVerifier = SecretTokens.New()
		});

		Assert.Equal(HttpStatusCode.BadRequest, stolen.StatusCode);

		using HttpResponseMessage legit = await _client.PostAsJsonAsync("/auth/oidc/exchange", new
		{
			code,
			codeVerifier = login.Verifier
		});

		Assert.Equal(HttpStatusCode.BadRequest, legit.StatusCode);

		GoogleLogin second = await LoginWithGoogle(NewGoogleUser());
		string secondCode = ClientQuery(second.Callback)["code"].ToString();

		using HttpResponseMessage once = await _client.PostAsJsonAsync("/auth/oidc/exchange", new
		{
			code = secondCode,
			codeVerifier = second.Verifier
		});

		Assert.Equal(HttpStatusCode.OK, once.StatusCode);

		using HttpResponseMessage twice = await _client.PostAsJsonAsync("/auth/oidc/exchange", new
		{
			code = secondCode,
			codeVerifier = second.Verifier
		});

		Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
	}

	[Fact]
	public async Task A_login_code_expires_after_a_minute()
	{
		GoogleLogin login = await LoginWithGoogle(NewGoogleUser());
		_factory.Clock.Advance(TimeSpan.FromSeconds(61));

		using HttpResponseMessage late = await _client.PostAsJsonAsync("/auth/oidc/exchange", new
		{
			code = ClientQuery(login.Callback)["code"].ToString(),
			codeVerifier = login.Verifier
		});

		Assert.Equal(HttpStatusCode.BadRequest, late.StatusCode);
	}
}
