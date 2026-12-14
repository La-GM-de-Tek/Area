using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Area.Tests.Features;

public class AboutEndpointTests(AboutEndpointTests.Factory factory) : IClassFixture<AboutEndpointTests.Factory>
{
    [Fact]
    public async Task Exposes_the_catalog_in_the_about_json_format()
    {
        var client = factory.CreateClient();

        using var response = await client.GetAsync("/about.json");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;

        Assert.False(string.IsNullOrEmpty(root.GetProperty("client").GetProperty("host").GetString()));
        Assert.True(root.GetProperty("server").GetProperty("current_time").GetInt64() > 0);

        var timer = Assert.Single(
            root.GetProperty("server").GetProperty("services").EnumerateArray(),
            s => s.GetProperty("name").GetString() == "timer");
        var actions = timer.GetProperty("actions").EnumerateArray().Select(a => a.GetProperty("name").GetString());
        Assert.Contains("every_day_at", actions);
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
            .UseSetting("POSTGRES_HOST", "localhost")
            .UseSetting("POSTGRES_DB", "area_tests")
            .UseSetting("POSTGRES_USER", "area")
            .UseSetting("POSTGRES_PASSWORD", "area")
            .ConfigureTestServices(services =>
            {
                var background = services
                    .Where(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType?.Assembly == typeof(Program).Assembly)
                    .ToList();
                background.ForEach(s => services.Remove(s));
            });
    }
}
