using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Area.Tests.Features.Auth;

[Collection(AuthCollection.Name)]
public partial class OidcLoginTests
{
	public static TheoryData<FakeGoogle.IdTokenTweaks> BadIdTokens => new TheoryData<FakeGoogle.IdTokenTweaks>()
		{
			new FakeGoogle.IdTokenTweaks(Nonce: "nonce-of-another-login"),
			new FakeGoogle.IdTokenTweaks(Audience: "another-app.apps.googleusercontent.com"),
			new FakeGoogle.IdTokenTweaks(SignWithUnknownKey: true),
		};

	private readonly AuthApiFactory _factory;
	private readonly HttpClient _client;

	public OidcLoginTests(AuthApiFactory factory)
	{
		_factory = factory;
		_client = factory.CreateApiClient();
	}

	[Fact]
	public async Task A_new_Google_user_gets_an_account_named_after_their_email()
	{
		string id = Guid.NewGuid().ToString("N")[..10];
		GoogleLogin login = await LoginWithGoogle(new FakeGoogle.GoogleUser($"sub-{id}", $"Jane.Doe+{id}@gmail.com"));

		JsonElement me = await MeAsync(await ExchangeAsync(login));
		Assert.Equal($"jane.doe{id}", me.GetProperty("username").GetString());
		Assert.Equal($"Jane.Doe+{id}@gmail.com", me.GetProperty("email").GetString());
	}

	[Fact]
	public async Task The_same_Google_account_always_logs_into_the_same_user()
	{
		FakeGoogle.GoogleUser user = NewGoogleUser();
		JsonElement first = await MeAsync(await ExchangeAsync(await LoginWithGoogle(user)));

		JsonElement second = await MeAsync(await ExchangeAsync(await LoginWithGoogle(user with
		{
			Email = $"new-{user.Email}"
		})));

		Assert.Equal(first.GetProperty("id").GetString(), second.GetProperty("id").GetString());
	}

	[Fact]
	public async Task A_verified_Google_email_is_linked_to_the_confirmed_local_account()
	{
		(string username, string email) = PasswordAuthTests.NewAccount();
		await RegisterAsync(username, email, confirm: true);

		JsonElement me = await MeAsync(
			await ExchangeAsync(
				await LoginWithGoogle(
					new FakeGoogle.GoogleUser(
						$"sub-{username}",
						email.ToUpperInvariant()
					)
				)
			)
		);
		Assert.Equal(username, me.GetProperty("username").GetString());

		using HttpResponseMessage passwordLogin = await _client.PostAsJsonAsync("/auth/login", new
		{
			username,
			password = "correct horse battery"
		});

		Assert.Equal(HttpStatusCode.OK, passwordLogin.StatusCode);
	}

	[Fact]
	public async Task Linking_an_unconfirmed_local_account_removes_the_password_nobody_proved()
	{
		(string username, string email) = PasswordAuthTests.NewAccount();
		await RegisterAsync(username, email, confirm: false);

		JsonElement me = await MeAsync(
			await ExchangeAsync(
				await LoginWithGoogle(
					new FakeGoogle.GoogleUser(
						$"sub-{username}",
						email
					)
				)
			)
		);
		Assert.Equal(username, me.GetProperty("username").GetString());

		using HttpResponseMessage passwordLogin = await _client.PostAsJsonAsync("/auth/login", new
		{
			username,
			password = "correct horse battery"
		});

		Assert.Equal(HttpStatusCode.Unauthorized, passwordLogin.StatusCode);
	}

	[Fact]
	public async Task An_unverified_Google_email_is_never_linked_to_an_existing_account()
	{
		(string username, string email) = PasswordAuthTests.NewAccount();
		await RegisterAsync(username, email, confirm: true);

		GoogleLogin login = await LoginWithGoogle(
			new FakeGoogle.GoogleUser(
				$"sub-{username}",
				email,
				EmailVerified: false
			)
		);
		Assert.Equal("account_exists", ClientQuery(login.Callback)["error"]);
	}

	[Fact]
	public async Task A_taken_username_gets_a_number()
	{
		string id = Guid.NewGuid().ToString("N")[..10];
		JsonElement first = await MeAsync(
			await ExchangeAsync(
				await LoginWithGoogle(
					new FakeGoogle.GoogleUser(
						$"a-{id}",
						$"dup{id}@a.example"
					)
				)
			)
		);
		JsonElement second = await MeAsync(
			await ExchangeAsync(
				await LoginWithGoogle(
					new FakeGoogle.GoogleUser(
						$"b-{id}",
						$"dup{id}@b.example"
					)
				)
			)
		);

		Assert.Equal($"dup{id}", first.GetProperty("username").GetString());
		Assert.Equal($"dup{id}2", second.GetProperty("username").GetString());
	}
}
