namespace Area.Server.Infra.Entities;

public sealed class OidcLoginRequest
{
	public Guid Id { get; set; }

	public required byte[] StateHash { get; set; }

	public required string Provider { get; set; }

	public required string Nonce { get; set; }

	public required string CodeVerifier { get; set; }

	public required string RedirectUri { get; set; }

	public required string ClientCodeChallenge { get; set; }

	public DateTimeOffset ExpiresAt { get; set; }

	public DateTimeOffset? ConsumedAt { get; set; }
}
