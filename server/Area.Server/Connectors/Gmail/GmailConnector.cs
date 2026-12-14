using Area.Core.Connectors;

namespace Area.Server.Connectors.Gmail;

/// <summary>
/// Gmail, through the user's OAuth2 connection (<c>/connections/gmail</c>).
/// Scopes: <c>gmail.readonly</c> for the trigger, <c>gmail.send</c> for the reaction.
/// </summary>
public sealed class GmailConnector(IHttpClientFactory http, TimeProvider time) : IConnector
{
    public string Id => "gmail";
    public AuthKind Auth => AuthKind.OAuth2;
    public IReadOnlyList<ITrigger> Triggers { get; } = [new MailReceivedTrigger(new GmailApi(http), time)];
    public IReadOnlyList<IReaction> Reactions { get; } = [new SendMailReaction(new GmailApi(http))];
}
