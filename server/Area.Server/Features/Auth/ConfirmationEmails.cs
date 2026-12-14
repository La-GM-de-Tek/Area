using Area.Server.Infra;
using Area.Server.Infra.Email;
using Area.Server.Infra.Entities;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Net.Mail;

namespace Area.Server.Features.Auth;

public sealed class ConfirmationEmails
{
	private readonly AreaDbContext _db;
	private readonly IEmailSender _sender;
	private readonly TimeProvider _clock;
	private readonly IOptions<AuthOptions> _options;
	private readonly ILogger<ConfirmationEmails> _logger;

	public ConfirmationEmails(
		AreaDbContext db,
		IEmailSender sender,
		TimeProvider clock,
		IOptions<AuthOptions> options,
		ILogger<ConfirmationEmails> logger)
	{
		_db = db;
		_sender = sender;
		_clock = clock;
		_options = options;
		_logger = logger;
	}

	public async Task SendAsync(User user, CancellationToken ct)
	{
		string token = await ReplaceTokenAsync(user.Id, ct);
		string link = QueryHelpers.AddQueryString(
			$"{_options.Value.WebPublicUrl.TrimEnd('/')}/confirm", "token", token);

		try
		{
			await _sender.SendAsync(user.Email, "Confirm your AREA account", Body(user.Username, link), ct);
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			_logger.LogError("Could not send the confirmation mail to user {UserId}: {Error}", user.Id, Describe(e));
		}
	}

	private static string Describe(Exception e) => e switch
	{
		SmtpException { InnerException: not null } smtp => $"SMTP {smtp.StatusCode}: {smtp.GetBaseException().Message}",
		SmtpException smtp => $"SMTP {smtp.StatusCode}",
		InvalidOperationException => e.Message,
		_ => e.GetType().Name,
	};

	private async Task<string> ReplaceTokenAsync(Guid userId, CancellationToken ct)
	{
		DateTimeOffset now = _clock.GetUtcNow();
		string token = SecretTokens.New();

		await _db.EmailConfirmations
			.Where(c => c.UserId == userId && c.ConsumedAt == null)
			.ExecuteUpdateAsync(c => c.SetProperty(x => x.ConsumedAt, now), ct);

		_db.EmailConfirmations.Add(new EmailConfirmation()
		{
			Id = Guid.CreateVersion7(),
			UserId = userId,
			TokenHash = SecretTokens.Hash(token),
			ExpiresAt = now + _options.Value.EmailConfirmationLifetime,
		});

		await _db.SaveChangesAsync(ct);
		return token;
	}

	private string Body(string username, string link) => $"""
		Hello {username},

		Open this link to confirm your AREA account:
		{link}

		It expires in {_options.Value.EmailConfirmationLifetime.TotalHours:0} hours. If it expired, log in
		with your username and password to receive a new one.

		If you did not create this account, ignore this mail.
		""";
}
