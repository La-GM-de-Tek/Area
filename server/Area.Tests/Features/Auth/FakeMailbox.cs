using Area.Server.Infra.Email;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Area.Tests.Features.Auth;

public sealed partial class FakeMailbox : IEmailSender
{
	private readonly ConcurrentQueue<(string To, string Body)> _mails = new ConcurrentQueue<(string To, string Body)>();

	public Task SendAsync(string to, string subject, string body, CancellationToken ct)
	{
		_mails.Enqueue((to, body));
		return Task.CompletedTask;
	}

	public int CountFor(string to) => _mails.Count(m => m.To == to);

	public string LastTokenFor(string to) =>
		TokenInLink().Match(_mails.Last(m => m.To == to).Body).Groups[1].Value;

	[GeneratedRegex(@"/confirm\?token=([A-Za-z0-9_-]+)")]
	private static partial Regex TokenInLink();
}
