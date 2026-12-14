namespace Area.Server.Features.Auth;

public sealed class AuthOptions
{
	public string ServerPublicUrl { get; set; } = "http://localhost:8080";

	public string WebPublicUrl { get; set; } = "http://localhost:8081";

	public List<string> AllowedRedirectUris { get; set; } = [];

	public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromDays(7);

	public TimeSpan EmailConfirmationLifetime { get; set; } = TimeSpan.FromHours(24);

	public TimeSpan OidcLoginLifetime { get; set; } = TimeSpan.FromMinutes(10);

	public TimeSpan LoginCodeLifetime { get; set; } = TimeSpan.FromSeconds(60);
}
