using System.Security.Claims;

namespace Area.Server.Features.Auth;

public static class ClaimsPrincipalExtensions
{
	public const string SessionIdClaim = "sid";

	public static Guid UserId(this ClaimsPrincipal user) =>
		Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

	public static Guid SessionId(this ClaimsPrincipal user) =>
		Guid.Parse(user.FindFirstValue(SessionIdClaim)!);
}
