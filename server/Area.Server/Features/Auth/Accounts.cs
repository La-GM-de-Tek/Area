using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Area.Server.Features.Auth;

public static partial class Accounts
{
	public const int UsernameMinLength = 3;
	public const int UsernameMaxLength = 32;

	[GeneratedRegex("^[A-Za-z0-9._-]{3,32}$")]
	public static partial Regex UsernamePattern();

	public static string Normalize(string value) => value.Trim().ToLowerInvariant();

	public static bool IsValidEmail(string email) =>
		email.Length <= 254 && MailAddress.TryCreate(email, out MailAddress? parsed) && parsed.Address == email;

	public static async Task<string> FreeUsernameFromEmailAsync(
		IQueryable<User> users, string email, CancellationToken ct)
	{
		string local = UsernameForbiddenChars().Replace(Normalize(email.Split('@')[0]), "");

		if (local.Length < UsernameMinLength)
		{
			local += "user";
		}

		string stem = local[..Math.Min(local.Length, UsernameMaxLength - 4)];
		List<string> similar = await users
			.Where(u => u.NormalizedUsername.StartsWith(stem))
			.Select(u => u.NormalizedUsername)
			.ToListAsync(ct);
		string candidate = local[..Math.Min(local.Length, UsernameMaxLength)];
		return FirstFree(candidate, stem, [.. similar]);
	}

	public static bool IsUniqueViolation(this DbUpdateException e) =>
		e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

	[GeneratedRegex("[^a-z0-9._-]")]
	private static partial Regex UsernameForbiddenChars();

	private static string FirstFree(string candidate, string stem, HashSet<string> taken)
	{
		if (!taken.Contains(candidate))
		{
			return candidate;
		}

		for (int i = 2; i < 1000; i++)
		{
			string numbered = $"{stem}{i}";

			if (!taken.Contains(numbered))
			{
				return numbered;
			}
		}

		return $"{stem}{Random.Shared.Next(1000, 10000)}";
	}
}
