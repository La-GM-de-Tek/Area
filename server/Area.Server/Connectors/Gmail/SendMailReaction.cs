using System.Buffers.Text;
using System.Net.Mail;
using System.Text;
using Area.Core.Connectors;

namespace Area.Server.Connectors.Gmail;

public sealed class SendMailReaction(GmailApi gmail) : IReaction
{
    public string Id => "send_mail";
    public string Description => "Sends an email from the connected Gmail account.";
    public ParamSchema Params { get; } = new([
        new ParamDefinition("to", ParamTypes.String, "Recipient address. Several: separate them with commas."),
        new ParamDefinition("subject", ParamTypes.String, "Subject. Can use {{ trigger.key }}."),
        new ParamDefinition("body", ParamTypes.String, "Plain text body. Can use {{ trigger.key }}."),
    ]);
    public IReadOnlyList<string> Outputs { get; } = ["message_id", "thread_id"];

    public async Task<NodeOutput> ExecuteAsync(ReactionContext ctx, CancellationToken ct)
    {
        string token = ctx.AccessToken ?? throw ConnectionRequiredException.NotConnected("gmail");
        string raw = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(BuildMessage(
            ctx.Params["to"], ctx.Params.GetValueOrDefault("subject", string.Empty), ctx.Params.GetValueOrDefault("body", string.Empty))));

        SentMessage sent = await gmail.SendAsync(token, raw, ct);
        return new NodeOutput(new Dictionary<string, string>
        {
            ["message_id"] = sent.Id,
            ["thread_id"] = sent.ThreadId,
        });
    }

    /// <summary>
    /// RFC 5322 message. Header values come from templates, so they may contain trigger data:
    /// line breaks are refused (header injection) and the subject is RFC 2047 encoded.
    /// </summary>
    public static string BuildMessage(string to, string subject, string body)
    {
        MailAddressCollection recipients = ParseRecipients(to);
        string singleLineSubject = subject.ReplaceLineEndings(" ").Trim();

        StringBuilder message = new();
        message.Append("To: ").Append(recipients.ToString()).Append("\r\n");
        message.Append("Subject: ").Append(EncodeHeader(singleLineSubject)).Append("\r\n");
        message.Append("MIME-Version: 1.0\r\n");
        message.Append("Content-Type: text/plain; charset=\"UTF-8\"\r\n");
        message.Append("Content-Transfer-Encoding: base64\r\n");
        message.Append("\r\n");
        message.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(body), Base64FormattingOptions.InsertLineBreaks));
        message.Append("\r\n");
        return message.ToString();
    }

    private static MailAddressCollection ParseRecipients(string to)
    {
        if (to.Contains('\r') || to.Contains('\n'))
        {
            throw new ArgumentException("The recipient must not contain line breaks.");
        }

        MailAddressCollection recipients = [];
        foreach (string address in to.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!MailAddress.TryCreate(address, out MailAddress? parsed))
            {
                throw new ArgumentException($"'{address}' is not a valid email address.");
            }

            recipients.Add(parsed);
        }

        return recipients.Count > 0 ? recipients : throw new ArgumentException("At least one recipient is needed.");
    }

    private static string EncodeHeader(string value) =>
        value.All(c => c is >= ' ' and <= '~') ? value : $"=?UTF-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes(value))}?=";
}
