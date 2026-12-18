using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Security.Cryptography;
using System.Text.Json;

namespace Area.Tests.Features;

public class AboutEndpointTests : IClassFixture<AboutEndpointTests.Factory>
{
	public sealed class Factory : WebApplicationFactory<Program>
	{
		protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
			.UseSetting("POSTGRES_HOST", "localhost")
			.UseSetting("POSTGRES_DB", "area_tests")
			.UseSetting("POSTGRES_USER", "area")
			.UseSetting("POSTGRES_PASSWORD", "area")
			.UseSetting("TOKEN_ENCRYPTION_KEY", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
			.UseSetting("Database:MigrateOnStartup", "false")
			.ConfigureTestServices(services =>
			{
				List<ServiceDescriptor> background = services
					.Where(s => s.ServiceType == typeof(IHostedService)
						&& s.ImplementationType?.Assembly == typeof(Program).Assembly)
					.ToList();
				background.ForEach(s => services.Remove(s));
			});
	}

	private readonly Factory _factory;

	public AboutEndpointTests(Factory factory)
	{
		_factory = factory;
	}

	[Fact]
	public async Task Exposes_the_catalog_in_the_about_json_format()
	{
		HttpClient client = _factory.CreateClient();

		using HttpResponseMessage response = await client.GetAsync("/about.json");
		response.EnsureSuccessStatusCode();
		using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
		JsonElement root = json.RootElement;

		Assert.False(string.IsNullOrEmpty(root.GetProperty("client").GetProperty("host").GetString()));
		Assert.True(root.GetProperty("server").GetProperty("current_time").GetInt64() > 0);

		JsonElement timer = Assert.Single(
			root.GetProperty("server").GetProperty("services").EnumerateArray(),
			s => s.GetProperty("name").GetString() == "timer");
		IEnumerable<string?> actions = timer.GetProperty(
			"actions"
		).EnumerateArray().Select(
			a => a.GetProperty(
				"name"
			).GetString()
		);
		Assert.Contains("every_day_at", actions);
	}

	[Fact]
	public async Task Lists_the_outputs_of_each_component()
	{
		HttpClient client = _factory.CreateClient();

		using JsonDocument json = JsonDocument.Parse(await client.GetStringAsync("/about.json"));
		JsonElement.ArrayEnumerator services = json.RootElement.GetProperty("server").GetProperty("services").EnumerateArray();

		JsonElement console = Assert.Single(services, s => s.GetProperty("name").GetString() == "console");
		JsonElement print = Assert.Single(console.GetProperty("reactions").EnumerateArray());
		Assert.Equal("print", print.GetProperty("name").GetString());
		Assert.Equal(["message"], print.GetProperty("outputs").EnumerateArray().Select(o => o.GetString()));

		JsonElement timer = Assert.Single(services, s => s.GetProperty("name").GetString() == "timer");
		JsonElement everyDay = Assert.Single(
			timer.GetProperty("actions").EnumerateArray(),
			a => a.GetProperty("name").GetString() == "every_day_at");
		Assert.Contains("time", everyDay.GetProperty("outputs").EnumerateArray().Select(o => o.GetString()));
	}
}
