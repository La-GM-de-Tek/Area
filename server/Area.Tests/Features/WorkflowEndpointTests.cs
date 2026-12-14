using Area.Tests.Features.Auth;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Area.Tests.Features;

[Collection(AuthCollection.Name)]
public class WorkflowEndpointTests
{
	private static readonly object ValidWorkflow = new
	{
		name = "Every morning",
		trigger = new
		{
			type = "timer.every_day_at",
			@params = new
			{
				time = "09:00"
			}
		},
		main = new[]
		{
			new
			{
				id = "n1",
				type = "console.print",
				@params = new
				{
					message = "It is {{ trigger.time }}"
				}
			}
		},
	};

	private readonly AuthApiFactory _factory;

	public WorkflowEndpointTests(AuthApiFactory factory)
	{
		_factory = factory;
	}

	[Theory]
	[InlineData("/workflows")]
	[InlineData("/runs")]
	public async Task Requires_a_session(string path)
	{
		HttpClient anonymous = _factory.CreateApiClient();

		using HttpResponseMessage response = await anonymous.GetAsync(path);

		Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
	}

	[Fact]
	public async Task Rejects_an_invalid_workflow_with_a_validation_problem()
	{
		HttpClient client = await SignedInClientAsync();
		var body = new
		{
			name = "",
			trigger = new
			{
				type = "timer.every_day_at",
				@params = new
				{
					time = "25:00"
				}
			},
			main = new[]
			{
				new
				{
					id = "n1",
					type = "console.print",
					@params = new
					{
						message = "{{ n2.message }}"
					}
				}
			},
		};

		using HttpResponseMessage response = await client.PostAsJsonAsync("/workflows", body);

		Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
		using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
		JsonElement errors = json.RootElement.GetProperty("errors");
		Assert.True(errors.TryGetProperty("name", out _));
		Assert.True(errors.TryGetProperty("trigger.params.time", out _));
		Assert.True(errors.TryGetProperty("main[0].params.message", out _));
	}

	[Fact]
	public async Task Rejects_parameters_that_are_objects()
	{
		HttpClient client = await SignedInClientAsync();
		var body = new
		{
			name = "Bad",
			trigger = new
			{
				type = "weather.temperature_below",
				@params = new
				{
					city = "Paris",
					threshold = 0
				}
			},
			main = new[]
			{
				new
				{
					id = "n1",
					type = "console.print",
					@params = new
					{
						message = new
						{
							text = "hi"
						}
					}
				}
			},
		};

		using HttpResponseMessage response = await client.PostAsJsonAsync("/workflows", body);

		using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
		JsonProperty error = Assert.Single(json.RootElement.GetProperty("errors").EnumerateObject());
		Assert.Equal("main[0].params.message", error.Name);
	}

	[Fact]
	public async Task The_owner_manages_a_workflow_from_creation_to_deletion()
	{
		HttpClient client = await SignedInClientAsync();

		using HttpResponseMessage created = await client.PostAsJsonAsync("/workflows", ValidWorkflow);
		Assert.Equal(HttpStatusCode.Created, created.StatusCode);
		string id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

		JsonElement listed = Assert.Single((await client.GetFromJsonAsync<JsonElement>("/workflows")).EnumerateArray());
		Assert.Equal(id, listed.GetProperty("id").GetString());
		Assert.True(listed.GetProperty("enabled").GetBoolean());

		using HttpResponseMessage disabled = await client.PatchAsJsonAsync($"/workflows/{id}", new
		{
			enabled = false
		});
		Assert.False((await disabled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("enabled").GetBoolean());

		using HttpResponseMessage deleted = await client.DeleteAsync($"/workflows/{id}");
		Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
		Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/workflows")).EnumerateArray());
	}

	[Fact]
	public async Task A_user_never_sees_nor_changes_another_users_workflow()
	{
		HttpClient owner = await SignedInClientAsync();
		HttpClient other = await SignedInClientAsync();
		using HttpResponseMessage created = await owner.PostAsJsonAsync("/workflows", ValidWorkflow);
		string id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

		Assert.Empty((await other.GetFromJsonAsync<JsonElement>("/workflows")).EnumerateArray());
		using HttpResponseMessage read = await other.GetAsync($"/workflows/{id}");
		using HttpResponseMessage updated = await other.PutAsJsonAsync($"/workflows/{id}", ValidWorkflow);
		using HttpResponseMessage patched = await other.PatchAsJsonAsync($"/workflows/{id}", new
		{
			enabled = false
		});
		using HttpResponseMessage deleted = await other.DeleteAsync($"/workflows/{id}");

		Assert.All([read, updated, patched, deleted], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
		using HttpResponseMessage stillThere = await owner.GetAsync($"/workflows/{id}");
		Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
	}

	private async Task<HttpClient> SignedInClientAsync()
	{
		HttpClient client = _factory.CreateApiClient();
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
			token = _factory.Mailbox.LastTokenFor(email)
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
}
