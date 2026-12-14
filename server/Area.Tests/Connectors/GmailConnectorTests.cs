using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;
using Area.Core.Connectors;
using Area.Server.Connectors.Gmail;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Time.Testing;

namespace Area.Tests.Connectors;

public class GmailConnectorTests
{
    private const string Token = "ya29.test-token";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static readonly long Cursor = Now.AddMinutes(-5).ToUnixTimeMilliseconds();

    [Fact]
    public void Is_an_OAuth2_service_with_a_trigger_and_a_reaction()
    {
        var connector = new GmailConnector(new FakeGmail(), new FakeTimeProvider(Now));

        Assert.Equal("gmail", connector.Id);
        Assert.Equal(AuthKind.OAuth2, connector.Auth);
        Assert.Equal("mail_received", Assert.Single(connector.Triggers).Id);
        Assert.Equal("send_mail", Assert.Single(connector.Reactions).Id);
    }

    [Fact]
    public async Task The_first_poll_starts_watching_from_now_without_firing()
    {
        var gmail = new FakeGmail();
        gmail.Inbox.Add(Mail("old", Now.AddDays(-1)));

        var result = await Trigger(gmail).PollAsync(new TriggerContext(new Dictionary<string, string>(), null, Token), default);

        Assert.Empty(result.Events);
        Assert.Equal(Now.ToUnixTimeMilliseconds().ToString(), result.NextCursor);
        Assert.Empty(gmail.Requests);
    }

    [Fact]
    public async Task Fires_once_per_new_mail_oldest_first_and_moves_the_cursor()
    {
        var gmail = new FakeGmail();
        var newest = Now.AddMinutes(-1);
        gmail.Inbox.Add(Mail("m2", newest, subject: "Café ☕", from: "Alice <alice@example.com>"));
        gmail.Inbox.Add(Mail("m1", Now.AddMinutes(-3)));
        gmail.Inbox.Add(Mail("seen", DateTimeOffset.FromUnixTimeMilliseconds(Cursor)));

        var result = await Trigger(gmail).PollAsync(Context(), default);

        Assert.Equal(["m1", "m2"], result.Events.Select(e => e.ExternalId));
        var last = result.Events[^1].Outputs;
        Assert.Equal("m2", last["message_id"]);
        Assert.Equal("thread-m2", last["thread_id"]);
        Assert.Equal("Alice <alice@example.com>", last["from"]);
        Assert.Equal("me@example.com", last["to"]);
        Assert.Equal("Café ☕", last["subject"]);
        Assert.Equal("Tom & Jerry", last["snippet"]);
        Assert.Equal(newest.ToString("O"), last["date"]);
        Assert.Equal(newest.ToUnixTimeMilliseconds().ToString(), result.NextCursor);
        Assert.All(gmail.Requests, r => Assert.Equal($"Bearer {Token}", r.Authorization));
    }

    [Fact]
    public async Task Keeps_the_cursor_when_nothing_is_new()
    {
        var result = await Trigger(new FakeGmail()).PollAsync(Context(), default);

        Assert.Empty(result.Events);
        Assert.Equal(Cursor.ToString(), result.NextCursor);
    }

    [Fact]
    public async Task Searches_the_inbox_after_the_cursor_with_the_filters()
    {
        var gmail = new FakeGmail();

        await Trigger(gmail).PollAsync(Context(("from", "boss@example.com"), ("query", "has:attachment")), default);

        var list = Assert.Single(gmail.Requests);
        var query = QueryHelpers.ParseQuery(list.Uri.Query)["q"].ToString();
        Assert.Equal($"in:inbox after:{Cursor / 1000} from:\"boss@example.com\" (has:attachment)", query);
    }

    [Fact]
    public async Task Polling_without_a_token_asks_to_connect_Gmail()
    {
        var ctx = new TriggerContext(new Dictionary<string, string>(), Cursor.ToString(), null);

        await Assert.ThrowsAsync<ConnectionRequiredException>(() => Trigger(new FakeGmail()).PollAsync(ctx, default));
    }

    [Fact]
    public async Task A_refused_token_asks_to_reconnect()
    {
        var gmail = new FakeGmail { Status = HttpStatusCode.Unauthorized };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Trigger(gmail).PollAsync(Context(), default));
        Assert.Contains("Connect Gmail again", error.Message);
    }

    [Fact]
    public async Task Sends_a_utf8_mail_and_returns_its_ids()
    {
        var gmail = new FakeGmail();
        var reaction = new SendMailReaction(new GmailApi(gmail));
        var parameters = new Dictionary<string, string>
        {
            ["to"] = "bob@example.com, Carol <carol@example.com>",
            ["subject"] = "Nouveau mail : Café",
            ["body"] = "Bonjour,\nça marche.",
        };

        var output = await reaction.ExecuteAsync(new ReactionContext(parameters, Token, "run:n1"), default);

        Assert.Equal("sent-1", output.Values["message_id"]);
        Assert.Equal("thread-sent-1", output.Values["thread_id"]);
        var send = Assert.Single(gmail.Requests);
        Assert.Equal(HttpMethod.Post, send.Method);
        Assert.EndsWith("/messages/send", send.Uri.AbsolutePath);
        Assert.Equal($"Bearer {Token}", send.Authorization);

        var raw = JsonDocument.Parse(send.Body!).RootElement.GetProperty("raw").GetString()!;
        var mime = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(raw));
        Assert.Contains("To: bob@example.com, \"Carol\" <carol@example.com>\r\n", mime);
        Assert.Contains($"Subject: =?UTF-8?B?{Convert.ToBase64String(Encoding.UTF8.GetBytes("Nouveau mail : Café"))}?=\r\n", mime);
        var body = mime[(mime.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4)..];
        Assert.Equal("Bonjour,\nça marche.", Encoding.UTF8.GetString(Convert.FromBase64String(body)));
    }

    [Fact]
    public void An_ascii_subject_is_left_readable_and_line_breaks_are_flattened()
    {
        var mime = SendMailReaction.BuildMessage("bob@example.com", "Hello\r\nBcc: eve@example.com", "Hi");

        Assert.Contains("Subject: Hello Bcc: eve@example.com\r\n", mime);
        Assert.DoesNotContain("\r\nBcc:", mime);
    }

    [Theory]
    [InlineData("not an address")]
    [InlineData("bob@example.com\r\nBcc: eve@example.com")]
    [InlineData(" , ")]
    public void Refuses_an_invalid_recipient(string to)
    {
        Assert.Throws<ArgumentException>(() => SendMailReaction.BuildMessage(to, "Subject", "Body"));
    }

    [Fact]
    public async Task Sending_without_a_token_asks_to_connect_Gmail()
    {
        var reaction = new SendMailReaction(new GmailApi(new FakeGmail()));
        var parameters = new Dictionary<string, string> { ["to"] = "bob@example.com", ["subject"] = "s", ["body"] = "b" };

        await Assert.ThrowsAsync<ConnectionRequiredException>(
            () => reaction.ExecuteAsync(new ReactionContext(parameters, null, "run:n1"), default));
    }

    private static MailReceivedTrigger Trigger(FakeGmail gmail) => new(new GmailApi(gmail), new FakeTimeProvider(Now));

    private static TriggerContext Context(params (string Name, string Value)[] parameters) =>
        new(parameters.ToDictionary(p => p.Name, p => p.Value), Cursor.ToString(), Token);

    private static FakeGmail.Message Mail(string id, DateTimeOffset at, string subject = "Hello", string from = "bob@example.com") =>
        new(id, at, subject, from);

    private sealed class FakeGmail : IHttpClientFactory
    {
        public sealed record Message(string Id, DateTimeOffset At, string Subject, string From);

        public sealed record Request(HttpMethod Method, Uri Uri, string? Authorization, string? Body);

        public List<Message> Inbox { get; } = [];

        public List<Request> Requests { get; } = [];

        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;

        public HttpClient CreateClient(string name) => new(new Handler(this));

        private sealed class Handler(FakeGmail gmail) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
                gmail.Requests.Add(new Request(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), body));

                if (gmail.Status != HttpStatusCode.OK)
                {
                    return new HttpResponseMessage(gmail.Status);
                }

                var path = request.RequestUri!.AbsolutePath;
                object response = path switch
                {
                    "/gmail/v1/users/me/messages" => new { messages = gmail.Inbox.Select(m => new { id = m.Id, threadId = $"thread-{m.Id}" }) },
                    "/gmail/v1/users/me/messages/send" => new { id = "sent-1", threadId = "thread-sent-1" },
                    _ => MessageResource(gmail.Inbox.Single(m => path.EndsWith($"/{m.Id}", StringComparison.Ordinal))),
                };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(response)) };
            }

            private static object MessageResource(Message m) => new
            {
                id = m.Id,
                threadId = $"thread-{m.Id}",
                snippet = "Tom &amp; Jerry",
                internalDate = m.At.ToUnixTimeMilliseconds().ToString(),
                payload = new
                {
                    headers = new[]
                    {
                        new { name = "From", value = m.From },
                        new { name = "To", value = "me@example.com" },
                        new { name = "Subject", value = m.Subject },
                    },
                },
            };
        }
    }
}
