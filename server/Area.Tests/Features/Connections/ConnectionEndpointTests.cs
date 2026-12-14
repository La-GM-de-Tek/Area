using Area.Core.Connectors;
using Area.Server.Features.Connections;
using Area.Server.Infra;
using Area.Server.Infra.Crypto;
using Area.Server.Infra.Entities;
using Area.Tests.Features.Auth;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Area.Tests.Features.Connections;

[Collection(AuthCollection.Name)]
public class ConnectionEndpointTests
{
	private readonly AuthApiFactory _factory;

	public ConnectionEndpointTests(AuthApiFactory factory)
	{
		_factory = factory;
	}

	[Theory]
	[InlineData("GET", "/connections")]
	[InlineData("DELETE", "/connections/gmail")]
	[InlineData("POST", "/connections/gmail/authorize")]
	[InlineData("POST", "/connections/gmail/complete")]
	public async Task Requires_a_session(string method, string path)
	{
		using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), path)
		{
			Content = JsonContent.Create(new { })
		};

		using HttpResponseMessage response = await _factory.CreateApiClient().SendAsync(request);

		Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
	}

	[Fact]
	public async Task Connects_Gmail_and_stores_its_tokens_encrypted()
	{
		HttpClient client = await _factory.SignedInClientAsync();

		Uri authorization = await AuthorizeAsync(client);
		Dictionary<string, StringValues> asked = QueryHelpers.ParseQuery(authorization.Query);
		Assert.Equal(
			[OAuthServices.GmailReadonlyScope, OAuthServices.GmailSendScope],
			asked["scope"].ToString().Split(' '));
		Assert.Equal("offline", asked["access_type"]);
		Assert.Equal("consent", asked["prompt"]);
		Assert.Equal("http://localhost:8080/connections/gmail/callback", asked["redirect_uri"]);

		string code = await CallbackAsync(authorization);
		using HttpResponseMessage complete = await CompleteAsync(client, code);

		Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
		JsonElement connection = await complete.Content.ReadFromJsonAsync<JsonElement>();
		Assert.Equal("gmail", connection.GetProperty("service").GetString());

		JsonElement list = await client.GetFromJsonAsync<JsonElement>("/connections");
		Assert.Equal("gmail", Assert.Single(list.EnumerateArray()).GetProperty("service").GetString());

		ServiceConnection stored = await StoredAsync(await UserIdAsync(client));
		Assert.StartsWith("v1:", stored.AccessToken);
		Assert.DoesNotContain("gmail-access", stored.AccessToken);
		Assert.StartsWith("v1:", stored.RefreshToken);
		Assert.DoesNotContain("gmail-refresh", stored.RefreshToken);
	}

	[Fact]
	public async Task Refuses_a_redirect_uri_outside_the_allow_list()
	{
		HttpClient client = await _factory.SignedInClientAsync();

		using HttpResponseMessage response = await client.PostAsJsonAsync("/connections/gmail/authorize", new
		{
			redirectUri = "https://evil.example.com/connections/callback"
		});

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
	}

	[Fact]
	public async Task An_unknown_service_is_not_found()
	{
		HttpClient client = await _factory.SignedInClientAsync();

		using HttpResponseMessage response = await client.PostAsJsonAsync("/connections/myspace/authorize", new
		{
			redirectUri = AuthApiFactory.ConnectionsCallback
		});

		Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
	}

	[Fact]
	public async Task A_replayed_callback_is_rejected()
	{
		HttpClient client = await _factory.SignedInClientAsync();
		Uri authorization = await AuthorizeAsync(client);
		(string state, string googleCode) = _factory.Google.AuthorizeConnection(authorization);
		string callback = $"/connections/gmail/callback?state={state}&code={googleCode}";

		(await _factory.CreateApiClient().GetAsync(callback)).Dispose();
		using HttpResponseMessage replay = await _factory.CreateApiClient().GetAsync(callback);

		Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
	}

	[Fact]
	public async Task A_refusal_on_Google_goes_back_to_the_client_with_an_error()
	{
		HttpClient client = await _factory.SignedInClientAsync();
		Uri authorization = await AuthorizeAsync(client);
		(string state, _) = _factory.Google.AuthorizeConnection(authorization);

		using HttpResponseMessage callback = await _factory.CreateApiClient()
			.GetAsync($"/connections/gmail/callback?state={state}&error=access_denied");

		Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
		Assert.Equal($"{AuthApiFactory.ConnectionsCallback}?error=access_denied", callback.Headers.Location!.ToString());
	}

	[Fact]
	public async Task Another_user_cannot_complete_the_connection()
	{
		HttpClient owner = await _factory.SignedInClientAsync();
		HttpClient attacker = await _factory.SignedInClientAsync();
		string code = await CallbackAsync(await AuthorizeAsync(owner));

		using HttpResponseMessage response = await CompleteAsync(attacker, code);

		Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
		Assert.Empty((await attacker.GetFromJsonAsync<JsonElement>("/connections")).EnumerateArray());
	}

	[Fact]
	public async Task The_one_time_code_works_once()
	{
		HttpClient client = await _factory.SignedInClientAsync();
		string code = await CallbackAsync(await AuthorizeAsync(client));

		(await CompleteAsync(client, code)).Dispose();
		using HttpResponseMessage again = await CompleteAsync(client, code);

		Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
	}

	[Fact]
	public async Task A_partial_consent_is_refused_and_revoked()
	{
		HttpClient client = await _factory.SignedInClientAsync();
		Uri authorization = await AuthorizeAsync(client);
		(string state, string googleCode) =
			_factory.Google.AuthorizeConnection(authorization, [OAuthServices.GmailReadonlyScope]);
		string code = await CallbackAsync(state, googleCode);

		using HttpResponseMessage response = await CompleteAsync(client, code);

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>();
		Assert.Contains(OAuthServices.GmailSendScope, problem.GetProperty("errors").GetProperty("scope")[0].GetString());
		Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/connections")).EnumerateArray());
	}

	[Fact]
	public async Task Disconnecting_revokes_the_grant_and_forgets_the_tokens()
	{
		HttpClient client = await ConnectedClientAsync();
		Guid userId = await UserIdAsync(client);
		int revokedBefore = _factory.Google.Revoked.Count;

		using HttpResponseMessage response = await client.DeleteAsync("/connections/gmail");

		Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
		Assert.StartsWith("gmail-refresh-", _factory.Google.Revoked.ElementAt(revokedBefore));
		Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/connections")).EnumerateArray());
		Assert.False(await WithDbAsync(db => db.ServiceConnections.AnyAsync(c => c.UserId == userId)));

		using HttpResponseMessage again = await client.DeleteAsync("/connections/gmail");
		Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
	}

	[Fact]
	public async Task An_expired_access_token_is_refreshed()
	{
		HttpClient client = await ConnectedClientAsync();
		Guid userId = await UserIdAsync(client);
		string first = await AccessTokenAsync(userId);
		await ExpireAccessTokenAsync(userId);

		string refreshed = await AccessTokenAsync(userId);

		Assert.StartsWith("gmail-access-", refreshed);
		Assert.NotEqual(first, refreshed);
		Assert.Equal(refreshed, await AccessTokenAsync(userId));
		ServiceConnection stored = await StoredAsync(userId);
		Assert.True(stored.AccessTokenExpiresAt > _factory.Clock.GetUtcNow().AddMinutes(30));
	}

	[Fact]
	public async Task A_grant_revoked_on_Google_removes_the_connection()
	{
		HttpClient client = await ConnectedClientAsync();
		Guid userId = await UserIdAsync(client);
		await ExpireAccessTokenAsync(userId);
		ServiceConnection stored = await StoredAsync(userId);
		ITokenProtector protector = _factory.Services.GetRequiredService<ITokenProtector>();
		_factory.Google.RevokeOnGoogleSide(protector.Unprotect(stored.RefreshToken!, $"{userId}:gmail:refresh"));

		await Assert.ThrowsAsync<ConnectionRequiredException>(() => AccessTokenAsync(userId));

		Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/connections")).EnumerateArray());
	}

	[Fact]
	public async Task A_Gmail_workflow_needs_Gmail_to_be_connected()
	{
		HttpClient client = await _factory.SignedInClientAsync();
		object workflow = new
		{
			name = "Forward my mails",
			trigger = new
			{
				type = "gmail.mail_received",
				@params = new
				{
					from = "boss@example.com"
				}
			},
			main = new[]
			{
				new
				{
					id = "n1",
					type = "gmail.send_mail",
					@params = new
					{
						to = "me@example.com",
						subject = "Fwd: {{ trigger.subject }}",
						body = "{{ trigger.snippet }}"
					}
				}
			},
		};

		using HttpResponseMessage refused = await client.PostAsJsonAsync("/workflows", workflow);

		Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
		JsonElement errors = (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
		Assert.Contains("not connected", errors.GetProperty("trigger.type")[0].GetString());
		Assert.True(errors.TryGetProperty("main[0].type", out _));

		await ConnectAsync(client);
		using HttpResponseMessage created = await client.PostAsJsonAsync("/workflows", workflow);

		Assert.Equal(HttpStatusCode.Created, created.StatusCode);
	}

	private async Task<HttpClient> ConnectedClientAsync()
	{
		HttpClient client = await _factory.SignedInClientAsync();
		await ConnectAsync(client);
		return client;
	}

	private async Task ConnectAsync(HttpClient client)
	{
		using HttpResponseMessage complete = await CompleteAsync(client, await CallbackAsync(await AuthorizeAsync(client)));
		complete.EnsureSuccessStatusCode();
	}

	private static async Task<Uri> AuthorizeAsync(HttpClient client)
	{
		using HttpResponseMessage response = await client.PostAsJsonAsync("/connections/gmail/authorize", new
		{
			redirectUri = AuthApiFactory.ConnectionsCallback
		});
		response.EnsureSuccessStatusCode();
		JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
		return new Uri(body.GetProperty("authorizationUrl").GetString()!);
	}

	private Task<string> CallbackAsync(Uri authorization)
	{
		(string state, string googleCode) = _factory.Google.AuthorizeConnection(authorization);
		return CallbackAsync(state, googleCode);
	}

	private async Task<string> CallbackAsync(string state, string googleCode)
	{
		using HttpResponseMessage callback = await _factory.CreateApiClient()
			.GetAsync($"/connections/gmail/callback?state={Uri.EscapeDataString(state)}&code={googleCode}");

		Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
		Uri location = callback.Headers.Location!;
		Assert.Equal(AuthApiFactory.ConnectionsCallback, location.GetLeftPart(UriPartial.Path));
		return QueryHelpers.ParseQuery(location.Query)["code"]!;
	}

	private static Task<HttpResponseMessage> CompleteAsync(HttpClient client, string code) =>
		client.PostAsJsonAsync("/connections/gmail/complete", new
		{
			code
		});

	private static async Task<Guid> UserIdAsync(HttpClient client) =>
		(await client.GetFromJsonAsync<JsonElement>("/auth/me")).GetProperty("id").GetGuid();

	private async Task<string> AccessTokenAsync(Guid userId)
	{
		await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
		return await scope.ServiceProvider.GetRequiredService<ConnectionTokens>().GetAccessTokenAsync(userId, "gmail", default);
	}

	private Task ExpireAccessTokenAsync(Guid userId) =>
		WithDbAsync(db => db.ServiceConnections
			.Where(c => c.UserId == userId)
			.ExecuteUpdateAsync(s => s.SetProperty(c => c.AccessTokenExpiresAt, _factory.Clock.GetUtcNow().AddMinutes(-1))));

	private Task<ServiceConnection> StoredAsync(Guid userId) =>
		WithDbAsync(db => db.ServiceConnections.AsNoTracking().SingleAsync(c => c.UserId == userId));

	private async Task<T> WithDbAsync<T>(Func<AreaDbContext, Task<T>> query)
	{
		await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
		return await query(scope.ServiceProvider.GetRequiredService<AreaDbContext>());
	}
}
