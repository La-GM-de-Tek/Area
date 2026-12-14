using Area.Server.Features.Auth.Oidc;
using Area.Server.Infra.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace Area.Tests.Features.Auth;

public sealed class AuthApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
	public const string GoogleClientId = "test-client-id.apps.googleusercontent.com";
	public const string GoogleClientSecret = "test-client-secret";
	public const string WebCallback = "http://localhost:8081/auth/callback";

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
			.UseSetting("RateLimiting:Auth:PermitLimit", "100000");

		builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<IEmailSender>();
				services.AddSingleton<IEmailSender>(Mailbox);
				services.RemoveAll<TimeProvider>();
				services.AddSingleton<TimeProvider>(Clock);
				services.AddHttpClient(OidcProviders.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Google);
			});
	}
}
