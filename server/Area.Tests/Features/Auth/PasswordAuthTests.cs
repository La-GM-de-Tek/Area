using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Area.Tests.Features.Auth;

[Collection(AuthCollection.Name)]
public class PasswordAuthTests
{
	private readonly AuthApiFactory _factory;
	private readonly HttpClient _client;

	public PasswordAuthTests(AuthApiFactory factory)
	{
		_factory = factory;
		_client = factory.CreateApiClient();
	}

	[Fact]
	public async Task Register_confirm_login_me_logout()
	{
		(string username, string email) = NewAccount();

		using HttpResponseMessage registered = await Register(username, email, "correct horse battery");
		Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
		Assert.Equal(1, _factory.Mailbox.CountFor(email));

		using HttpResponseMessage unconfirmed = await Login(username, "correct horse battery");
		Assert.Equal(HttpStatusCode.Forbidden, unconfirmed.StatusCode);
		Assert.Equal(2, _factory.Mailbox.CountFor(email));

		await ConfirmOnceAsync(email);

		using HttpResponseMessage loggedIn = await Login(username.ToUpperInvariant(), "correct horse battery");
		Assert.Equal(HttpStatusCode.OK, loggedIn.StatusCode);
		JsonElement session = await loggedIn.Content.ReadFromJsonAsync<JsonElement>();
		string bearer = session.GetProperty("token").GetString()!;
		Assert.True(session.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddDays(6));

		HttpResponseMessage me = await Me(bearer);
		Assert.Equal(HttpStatusCode.OK, me.StatusCode);
		JsonElement user = await me.Content.ReadFromJsonAsync<JsonElement>();
		Assert.Equal(username, user.GetProperty("username").GetString());
		Assert.Equal(email, user.GetProperty("email").GetString());

		await LogOutAsync(bearer);
	}

	[Fact]
	public async Task An_older_confirmation_link_stops_working_when_a_new_one_is_sent()
	{
		(string username, string email) = NewAccount();
		(await Register(username, email, "correct horse battery")).Dispose();
		string first = _factory.Mailbox.LastTokenFor(email);
		(await Login(username, "correct horse battery")).Dispose();

		using HttpResponseMessage old = await _client.PostAsJsonAsync("/auth/confirm", new
		{
			token = first
		});

		Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);

		using HttpResponseMessage current = await _client.PostAsJsonAsync("/auth/confirm", new
		{
			token = _factory.Mailbox.LastTokenFor(email)
		});

		Assert.Equal(HttpStatusCode.NoContent, current.StatusCode);
	}

	[Fact]
	public async Task An_expired_confirmation_link_is_refused()
	{
		(string username, string email) = NewAccount();
		(await Register(username, email, "correct horse battery")).Dispose();
		_factory.Clock.Advance(TimeSpan.FromHours(25));

		using HttpResponseMessage expired = await _client.PostAsJsonAsync("/auth/confirm", new
		{
			token = _factory.Mailbox.LastTokenFor(email)
		});

		Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
	}

	[Fact]
	public async Task Username_and_email_are_unique_whatever_the_case()
	{
		(string username, string email) = NewAccount();
		(await Register(username, email, "correct horse battery")).Dispose();

		using HttpResponseMessage sameName = await Register(
			username.ToUpperInvariant(),
			$"other-{email}",
			"correct horse battery"
		);
		Assert.Equal(HttpStatusCode.Conflict, sameName.StatusCode);
		using HttpResponseMessage sameEmail = await Register(
			$"{username}x",
			email.ToUpperInvariant(),
			"correct horse battery"
		);
		Assert.Equal(HttpStatusCode.Conflict, sameEmail.StatusCode);
	}

	[Theory]
	[InlineData("ab", "a@example.com", "long enough password")]
	[InlineData("has space", "a@example.com", "long enough password")]
	[InlineData("valid_name", "not-an-email", "long enough password")]
	[InlineData("valid_name", "a@example.com", "short")]
	public async Task Invalid_registrations_are_refused(string username, string email, string password)
	{
		using HttpResponseMessage response = await Register(username, email, password);
		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
	}

	[Fact]
	public async Task Wrong_password_and_unknown_user_get_the_same_answer()
	{
		(string username, string email) = NewAccount();
		(await Register(username, email, "correct horse battery")).Dispose();

		using HttpResponseMessage wrongPassword = await Login(username, "wrong password");
		using HttpResponseMessage unknownUser = await Login($"nobody{Guid.NewGuid():N}"[..20], "wrong password");
		Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, unknownUser.StatusCode);
		Assert.Equal(
			(await wrongPassword.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString(),
			(await unknownUser.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
	}

	[Fact]
	public async Task Protected_routes_need_a_valid_token()
	{
		Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/auth/me")).StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await Me("not-a-real-token")).StatusCode);
	}

	private async Task ConfirmOnceAsync(string email)
	{
		string token = _factory.Mailbox.LastTokenFor(email);

		using HttpResponseMessage confirmed = await _client.PostAsJsonAsync("/auth/confirm", new
		{
			token
		});

		Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);

		using HttpResponseMessage replayed = await _client.PostAsJsonAsync("/auth/confirm", new
		{
			token
		});

		Assert.Equal(HttpStatusCode.BadRequest, replayed.StatusCode);
	}

	private async Task LogOutAsync(string bearer)
	{
		using HttpRequestMessage logout = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
		logout.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
		using HttpResponseMessage loggedOut = await _client.SendAsync(logout);
		Assert.Equal(HttpStatusCode.NoContent, loggedOut.StatusCode);
		Assert.Equal(HttpStatusCode.Unauthorized, (await Me(bearer)).StatusCode);
	}

	internal static (string Username, string Email) NewAccount()
	{
		string id = Guid.NewGuid().ToString("N")[..12];
		return ($"user_{id}", $"user_{id}@example.com");
	}

	private Task<HttpResponseMessage> Register(string username, string email, string password) =>
		_client.PostAsJsonAsync("/auth/register", new
		{
			username,
			email,
			password
		});

	private Task<HttpResponseMessage> Login(string username, string password) =>
		_client.PostAsJsonAsync("/auth/login", new
		{
			username,
			password
		});

	private Task<HttpResponseMessage> Me(string bearer)
	{
		HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
		return _client.SendAsync(request);
	}
}
