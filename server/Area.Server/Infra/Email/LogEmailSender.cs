namespace Area.Server.Infra.Email;

/// <summary>
/// Used when SMTP_USER is empty (local development): the mail, confirmation link included,
/// goes to the server logs instead of a mailbox.
/// </summary>
public sealed partial class LogEmailSender : IEmailSender
{
	private readonly ILogger<LogEmailSender> _logger;

	public LogEmailSender(ILogger<LogEmailSender> logger)
	{
		_logger = logger;
	}

	public Task SendAsync(string to, string subject, string body, CancellationToken ct)
	{
		LogMail(to, subject, body);
		return Task.CompletedTask;
	}

	[LoggerMessage(
		Level = LogLevel.Warning,
		Message = "SMTP_USER is empty: mail to {To} not sent, printed here instead.\nSubject: {Subject}\n{Body}")]
	private partial void LogMail(string to, string subject, string body);
}
