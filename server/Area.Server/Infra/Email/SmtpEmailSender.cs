using System.Net;
using System.Net.Mail;

namespace Area.Server.Infra.Email;

public sealed class SmtpEmailSender : IEmailSender
{
	private readonly IConfiguration _config;

	public SmtpEmailSender(IConfiguration config)
	{
		_config = config;
	}

	public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
	{
		string host = InfraServiceCollectionExtensions.Required(_config, "SMTP_HOST");
		int port = int.Parse(_config["SMTP_PORT"] ?? "587");
		string user = InfraServiceCollectionExtensions.Required(_config, "SMTP_USER");
		string password = InfraServiceCollectionExtensions.Required(_config, "SMTP_PASSWORD");

		using SmtpClient client = new SmtpClient(host, port)
		{
			EnableSsl = true,
			Credentials = new NetworkCredential(user, password),
		};
		using MailMessage message = new MailMessage($"AREA <{user}>", to, subject, body);
		await client.SendMailAsync(message, ct);
	}
}
