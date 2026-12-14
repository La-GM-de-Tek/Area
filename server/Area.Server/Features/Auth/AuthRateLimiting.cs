using Microsoft.AspNetCore.RateLimiting;
using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;

namespace Area.Server.Features.Auth;

public static class AuthRateLimiting
{
	public const string Policy = "auth";

	public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration config)
	{
		int permitLimit = config.GetValue("RateLimiting:Auth:PermitLimit", 20);
		TimeSpan window = TimeSpan.FromSeconds(config.GetValue("RateLimiting:Auth:WindowSeconds", 60));

		services.AddRateLimiter(options =>
			{
				options.AddPolicy(Policy, http => RateLimitPartition.GetFixedWindowLimiter(
						ClientAddress(http),
						_ => new FixedWindowRateLimiterOptions()
						{
							PermitLimit = permitLimit,
							Window = window,
							QueueLimit = 0,
						}));

				options.OnRejected = (context, _) => RejectAsync(context, window);
			});

		return services;
	}

	public static string ClientAddress(HttpContext http) =>
		http.Connection.RemoteIpAddress switch
		{
			null => "unknown",
			{ IsIPv4MappedToIPv6: true } ip => ip.MapToIPv4().ToString(),
			IPAddress ip => ip.ToString(),
		};

	private static string SanitizeForLog(string? value) =>
		string.IsNullOrEmpty(value)
			? string.Empty
			: value.Replace("\r", string.Empty).Replace("\n", string.Empty);

	private static async ValueTask RejectAsync(OnRejectedContext context, TimeSpan window)
	{
		HttpContext http = context.HttpContext;
		int retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan wait)
			? Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds))
			: (int)window.TotalSeconds;

		http.RequestServices.GetRequiredService<ILoggerFactory>()
			.CreateLogger(typeof(AuthRateLimiting))
			.LogWarning(
			"Auth rate limit exceeded on {Method} {Path} from {RemoteAddress}",
			SanitizeForLog(http.Request.Method),
			SanitizeForLog(http.Request.Path.ToString()),
			SanitizeForLog(ClientAddress(http)));

		http.Response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
		await Results.Problem(
			statusCode: StatusCodes.Status429TooManyRequests,
			title: "Too many requests.",
			detail: $"Try again in {retryAfter} seconds.")
			.ExecuteAsync(http);
	}
}
