using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Area.Tests.Features;

public class WorkflowEndpointTests(AboutEndpointTests.Factory factory) : IClassFixture<AboutEndpointTests.Factory>
{
    [Fact]
    public async Task Rejects_an_invalid_workflow_with_a_validation_problem()
    {
        var client = factory.CreateClient();
        var body = new
        {
            name = "",
            trigger = new { type = "timer.every_day_at", @params = new { time = "25:00" } },
            main = new[] { new { id = "n1", type = "console.print", @params = new { message = "{{ n2.message }}" } } },
        };

        using var response = await client.PostAsJsonAsync("/workflows", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("trigger.params.time", out _));
        Assert.True(errors.TryGetProperty("main[0].params.message", out _));
    }

    [Fact]
    public async Task Rejects_parameters_that_are_objects()
    {
        var client = factory.CreateClient();
        var body = new
        {
            name = "Bad",
            trigger = new { type = "weather.temperature_below", @params = new { city = "Paris", threshold = 0 } },
            main = new[] { new { id = "n1", type = "console.print", @params = new { message = new { text = "hi" } } } },
        };

        using var response = await client.PostAsJsonAsync("/workflows", body);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = Assert.Single(json.RootElement.GetProperty("errors").EnumerateObject());
        Assert.Equal("main[0].params.message", error.Name);
    }

    [Fact]
    public async Task Lists_the_console_print_reaction_in_the_catalog()
    {
        var client = factory.CreateClient();

        using var json = JsonDocument.Parse(await client.GetStringAsync("/about.json"));

        var console = Assert.Single(
            json.RootElement.GetProperty("server").GetProperty("services").EnumerateArray(),
            s => s.GetProperty("name").GetString() == "console");
        Assert.Equal("print", Assert.Single(console.GetProperty("reactions").EnumerateArray()).GetProperty("name").GetString());
    }
}
