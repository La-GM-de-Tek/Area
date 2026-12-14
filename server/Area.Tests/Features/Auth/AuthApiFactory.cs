using Area.Server.Connectors.Gmail;
using Area.Server.Features.Auth.Oidc;
using Area.Server.Features.Connections;
using Area.Server.Infra.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Testcontainers.PostgreSql;

namespace Area.Tests.Features.Auth;

public sealed class AuthApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
	public const string GoogleClientId = "test-client-id.apps.googleusercontent.com";
	public const string GoogleClientSecret = "test-client-secret";
	public const string WebCallback = "http://localhost:8081/auth/callback";
	public const string ConnectionsCallback = "http://localhost:8081/connections/callback";

	private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:18-alpine")
		.WithDatabase("area_tests")
		.WithUsername("area")
		.WithPassword("area")
		.Build();

	public FakeGoogle Google { get; } = new FakeGoogle(GoogleClientId, GoogleClientSecret);

	public FakeMailbox Mailbox { get; } = new FakeMailbox();

	public FakeTimeProvider Clock { get; } = new FakeTimeProvider(DateTimeOffset.UtcNow);

	public Task InitializeAsync() => _db.StartAsync();

	public new Task DisposeAsync() => _db.DisposeAsync().AsTask();

	public HttpClient CreateApiClient() =>
		CreateClient(new WebApplicationFactoryClientOptions()
		{
			AllowAutoRedirect = false
		});

	public async Task<HttpClient> SignedInClientAsync()
	{
		HttpClient client = CreateApiClient();
		(string username, string email) = PasswordAuthTests.NewAccount();
		const string password = "correct horse battery";

		(await client.PostAsJsonAsync("/auth/register", new
		{
			username,
			email,
			password
		})).Dispose();
		(await client.PostAsJsonAsync("/auth/confirm", new
		{
			token = Mailbox.LastTokenFor(email)
		})).Dispose();
		using HttpResponseMessage login = await client.PostAsJsonAsync("/auth/login", new
		{
			username,
			password
		});
		login.EnsureSuccessStatusCode();
		string token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

		client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
		return client;
	}

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		builder
			.UseSetting("POSTGRES_HOST", _db.Hostname)
			.UseSetting("POSTGRES_PORT", _db.GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort).ToString())
			.UseSetting("POSTGRES_DB", "area_tests")
			.UseSetting("POSTGRES_USER", "area")
			.UseSetting("POSTGRES_PASSWORD", "area")
			.UseSetting("GOOGLE_CLIENT_ID", GoogleClientId)
			.UseSetting("GOOGLE_CLIENT_SECRET", GoogleClientSecret)
			.UseSetting("TOKEN_ENCRYPTION_KEY", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
			.UseSetting("RateLimiting:Auth:PermitLimit", "100000");

		builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<IEmailSender>();
				services.AddSingleton<IEmailSender>(Mailbox);
				services.RemoveAll<TimeProvider>();
				services.AddSingleton<TimeProvider>(Clock);
				services.AddHttpClient(OidcProviders.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Google);
				services.AddHttpClient(OAuthClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Google);
				// The hook scheduler runs during the tests: it must never reach the real Gmail.
				services.AddHttpClient(GmailApi.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Google);
			});
	}
}
