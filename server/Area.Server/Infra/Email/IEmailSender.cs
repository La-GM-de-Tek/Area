namespace Area.Server.Infra.Email;

public interface IEmailSender
{
	Task SendAsync(string to, string subject, string body, CancellationToken ct);
}
