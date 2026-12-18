using Microsoft.AspNetCore.Mvc.Testing;

namespace Area.Tests.Features;

public class StartupTests
{
	[Theory]
	[InlineData(null)]
	[InlineData("change-me-base64-32-bytes")]
	public void Refuses_to_start_without_a_valid_token_encryption_key(string? key)
	{
		using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
		{
			builder
				.UseSetting("POSTGRES_HOST", "localhost")
				.UseSetting("POSTGRES_DB", "area_tests")
				.UseSetting("POSTGRES_USER", "area")
				.UseSetting("POSTGRES_PASSWORD", "area")
				.UseSetting("Database:MigrateOnStartup", "false");
			if (key is not null)
			{
				builder.UseSetting("TOKEN_ENCRYPTION_KEY", key);
			}
		});

		InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

		Assert.Contains("TOKEN_ENCRYPTION_KEY", error.Message);
	}
}
