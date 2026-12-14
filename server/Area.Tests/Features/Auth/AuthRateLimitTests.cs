using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;

namespace Area.Tests.Features.Auth;

[Collection(AuthCollection.Name)]
public class AuthRateLimitTests
{
	private readonly AuthApiFactory _factory;

	public AuthRateLimitTests(AuthApiFactory factory)
	{
		_factory = factory;
	}

	[Fact]
	public async Task A_password_guessing_loop_gets_429_with_Retry_After()
	{
		using WebApplicationFactory<Program> limited = _factory.WithWebHostBuilder(
			b => b.UseSetting(
				"RateLimiting:Auth:PermitLimit",
				"3"
			)
		);

		using HttpClient client = limited.CreateClient(new WebApplicationFactoryClientOptions()
		{
			AllowAutoRedirect = false
		});

		List<HttpResponseMessage> responses = await GuessPasswordsAsync(client, 5);

		Assert.Equal(
			[
				HttpStatusCode.Unauthorized,
				HttpStatusCode.Unauthorized,
				HttpStatusCode.Unauthorized,
				HttpStatusCode.TooManyRequests,
				HttpStatusCode.TooManyRequests
			],
			responses.Select(r => r.StatusCode)
		);
		Assert.True(responses[^1].Headers.RetryAfter?.Delta?.TotalSeconds >= 1);

		foreach (HttpResponseMessage response in responses)
		{
			response.Dispose();
		}
	}

	private static async Task<List<HttpResponseMessage>> GuessPasswordsAsync(HttpClient client, int attempts)
	{
		List<HttpResponseMessage> responses = [];

		for (int i = 0; i < attempts; i++)
		{
			HttpResponseMessage response = await client.PostAsJsonAsync("/auth/login", new
			{
				username = "victim",
				password = $"guess-{i}"
			});

			responses.Add(response);
		}

		return responses;
	}
}
