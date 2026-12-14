using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Area.Server.Features.Auth;

public static class AccountEndpoints
{
	private static readonly Lazy<string> DummyHash = new Lazy<string>(() =>
		new PasswordHasher<User>().HashPassword(null!, SecretTokens.New()));

	public sealed record RegisterRequest(string? Username, string? Email, string? Password);

	public sealed record ConfirmRequest(string? Token);

	public sealed record LoginRequest(string? Username, string? Password);

	public sealed record UserResponse(Guid Id, string Username, string Email);

	public static RouteGroupBuilder MapAccounts(this RouteGroupBuilder auth)
	{
		auth.MapPost("/register", Register).WithName("register").RequireRateLimiting(AuthRateLimiting.Policy);
		auth.MapPost("/confirm", Confirm).WithName("confirmAccount").RequireRateLimiting(AuthRateLimiting.Policy);
		auth.MapPost("/login", Login).WithName("login").RequireRateLimiting(AuthRateLimiting.Policy);
		auth.MapPost("/logout", Logout).WithName("logout").RequireAuthorization();
		auth.MapGet("/me", Me).WithName("getCurrentUser").RequireAuthorization();
		return auth;
	}

	private static async Task<IResult> Register(
		RegisterRequest request, [AsParameters] RegisterServices services, CancellationToken ct)
	{
		Dictionary<string, string[]> errors = ValidateRegistration(request);

		if (errors.Count > 0)
		{
			return Results.ValidationProblem(errors);
		}

		User user = NewUser(request, services);

		if (!await TryAddAsync(services.Db, user, ct))
		{
			return Results.Problem(
				statusCode: StatusCodes.Status409Conflict,
				title: "Username or email already taken."
			);
		}

		await services.Confirmations.SendAsync(user, ct);
		return Results.Created("/auth/me", ToResponse(user));
	}

	private static Dictionary<string, string[]> ValidateRegistration(RegisterRequest request)
	{
		Dictionary<string, string[]> errors = [];

		if (request.Username is null || !Accounts.UsernamePattern().IsMatch(request.Username))
		{
			errors["username"] = ["3 to 32 characters: letters, digits, '.', '_' or '-'."];
		}

		if (request.Email is null || !Accounts.IsValidEmail(request.Email.Trim()))
		{
			errors["email"] = ["Not a valid email address."];
		}

		if (request.Password is not { Length: >= 8 and <= 128 })
		{
			errors["password"] = ["8 to 128 characters."];
		}

		return errors;
	}

	private static User NewUser(RegisterRequest request, RegisterServices services)
	{
		string email = request.Email!.Trim();

		User user = new User()
		{
			Id = Guid.CreateVersion7(),
			Username = request.Username!,
			NormalizedUsername = Accounts.Normalize(request.Username!),
			Email = email,
			NormalizedEmail = Accounts.Normalize(email),
			CreatedAt = services.Clock.GetUtcNow(),
		};

		user.PasswordHash = services.Hasher.HashPassword(user, request.Password!);
		return user;
	}

	private static async Task<bool> TryAddAsync(AreaDbContext db, User user, CancellationToken ct)
	{
		bool taken = await db.Users.AnyAsync(
			u => u.NormalizedUsername == user.NormalizedUsername || u.NormalizedEmail == user.NormalizedEmail, ct);

		if (taken)
		{
			return false;
		}

		db.Users.Add(user);

		try
		{
			await db.SaveChangesAsync(ct);
		}
		catch (DbUpdateException e) when (e.IsUniqueViolation())
		{
			return false;
		}

		return true;
	}

	private static async Task<IResult> Confirm(
		ConfirmRequest request, AreaDbContext db, TimeProvider clock, CancellationToken ct)
	{
		if (string.IsNullOrEmpty(request.Token))
		{
			return Results.ValidationProblem(new Dictionary<string, string[]>()
			{
				["token"] = ["Required."]
			});
		}

		byte[] hash = SecretTokens.Hash(request.Token);
		DateTimeOffset now = clock.GetUtcNow();

		int consumed = await db.EmailConfirmations
			.Where(c => c.TokenHash == hash && c.ConsumedAt == null && c.ExpiresAt > now)
			.ExecuteUpdateAsync(c => c.SetProperty(x => x.ConsumedAt, now), ct);

		if (consumed == 0)
		{
			return Results.Problem(
				statusCode: StatusCodes.Status400BadRequest, title: "Unknown, expired or already used token.");
		}

		Guid userId = await db.EmailConfirmations.Where(c => c.TokenHash == hash).Select(c => c.UserId).SingleAsync(ct);
		await db.Users
			.Where(u => u.Id == userId && u.EmailConfirmedAt == null)
			.ExecuteUpdateAsync(u => u.SetProperty(x => x.EmailConfirmedAt, now), ct);
		return Results.NoContent();
	}

	private static async Task<IResult> Login(
		LoginRequest request, [AsParameters] LoginServices services, CancellationToken ct)
	{
		if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
		{
			return Results.ValidationProblem(
				new Dictionary<string, string[]>()
				{
					["username"] = ["Username and password are required."]
				}
			);
		}

		string normalized = Accounts.Normalize(request.Username);
		User? user = await services.Db.Users.FirstOrDefaultAsync(u => u.NormalizedUsername == normalized, ct);
		PasswordVerificationResult result = Verify(services.Hasher, user, request.Password);

		if (user is null || result == PasswordVerificationResult.Failed)
		{
			services.Logger.LogInformation(
				"Failed password login from {RemoteAddress}", AuthRateLimiting.ClientAddress(services.Http));
			return Results.Problem(
				statusCode: StatusCodes.Status401Unauthorized, title: "Wrong username or password.");
		}

		if (result == PasswordVerificationResult.SuccessRehashNeeded)
		{
			user.PasswordHash = services.Hasher.HashPassword(user, request.Password);
			await services.Db.SaveChangesAsync(ct);
		}

		if (user.EmailConfirmedAt is null)
		{
			return await ResendConfirmationAsync(services.Confirmations, user, ct);
		}

		return Results.Ok(await services.Sessions.CreateAsync(user.Id, ct));
	}

	private static async Task<IResult> ResendConfirmationAsync(
		ConfirmationEmails confirmations, User user, CancellationToken ct)
	{
		await confirmations.SendAsync(user, ct);
		return Results.Problem(
			statusCode: StatusCodes.Status403Forbidden,
			title: "Account not confirmed.",
			detail: "A new confirmation link was sent by email.");
	}

	private static PasswordVerificationResult Verify(IPasswordHasher<User> hasher, User? user, string password)
	{
		if (user?.PasswordHash is string hash)
		{
			return hasher.VerifyHashedPassword(user, hash, password);
		}

		hasher.VerifyHashedPassword(null!, DummyHash.Value, password);
		return PasswordVerificationResult.Failed;
	}

	private static async Task<IResult> Logout(ClaimsPrincipal principal, AreaDbContext db, CancellationToken ct)
	{
		Guid sessionId = principal.SessionId();
		await db.Sessions.Where(s => s.Id == sessionId).ExecuteDeleteAsync(ct);
		return Results.NoContent();
	}

	private static async Task<IResult> Me(ClaimsPrincipal principal, AreaDbContext db, CancellationToken ct)
	{
		Guid userId = principal.UserId();
		User? user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
		return user is null
			? Results.Problem(
				statusCode: StatusCodes.Status401Unauthorized, title: "Missing, invalid or expired token.")
			: Results.Ok(ToResponse(user));
	}

	private static UserResponse ToResponse(User user) => new UserResponse(user.Id, user.Username, user.Email);

	private sealed record RegisterServices(
			AreaDbContext Db, IPasswordHasher<User> Hasher, ConfirmationEmails Confirmations, TimeProvider Clock);

	private sealed record LoginServices(
			AreaDbContext Db,
			IPasswordHasher<User> Hasher,
			Sessions Sessions,
			ConfirmationEmails Confirmations,
			HttpContext Http,
			ILogger<LoginRequest> Logger);
}
