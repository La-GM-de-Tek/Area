using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Area.Server.Connectors.Gmail;

public sealed record GmailMessage(
    string Id,
    string ThreadId,
    DateTimeOffset ReceivedAt,
    string Snippet,
    IReadOnlyDictionary<string, string> Headers);

public sealed record SentMessage(string Id, string ThreadId);

/// <summary>
/// The few Gmail REST calls the connector needs (https://developers.google.com/gmail/api/reference/rest).
/// </summary>
public sealed class GmailApi(IHttpClientFactory http)
{
    public const string HttpClientName = "gmail";
    private const string BaseUrl = "https://gmail.googleapis.com/gmail/v1/users/me/";
    private static readonly string[] MetadataHeaders = ["From", "To", "Subject", "Date"];

    public async Task<IReadOnlyList<string>> ListMessageIdsAsync(string token, string query, int max, CancellationToken ct)
    {
        string url = $"{BaseUrl}messages?maxResults={max}&q={Uri.EscapeDataString(query)}";
        MessageList? list = await SendAsync<MessageList>(HttpMethod.Get, url, token, null, ct);
        return [.. (list?.Messages ?? []).Select(m => m.Id)];
    }

    public async Task<GmailMessage> GetMessageAsync(string token, string id, CancellationToken ct)
    {
        string headers = string.Concat(MetadataHeaders.Select(h => $"&metadataHeaders={h}"));
        string url = $"{BaseUrl}messages/{Uri.EscapeDataString(id)}?format=metadata{headers}";
        MessageResource message = await SendAsync<MessageResource>(HttpMethod.Get, url, token, null, ct)
            ?? throw new InvalidOperationException("Gmail answered an empty message.");

        Dictionary<string, string> byName = new(StringComparer.OrdinalIgnoreCase);
        foreach (Header header in message.Payload?.Headers ?? [])
        {
            byName.TryAdd(header.Name, header.Value);
        }

        long internalDate = long.Parse(message.InternalDate ?? "0", CultureInfo.InvariantCulture);
        return new GmailMessage(
            message.Id,
            message.ThreadId ?? message.Id,
            DateTimeOffset.FromUnixTimeMilliseconds(internalDate),
            WebUtility.HtmlDecode(message.Snippet ?? string.Empty),
            byName);
    }

    /// <param name="raw">The whole RFC 5322 message, base64url.</param>
    public async Task<SentMessage> SendAsync(string token, string raw, CancellationToken ct)
    {
        SendResponse sent = await SendAsync<SendResponse>(HttpMethod.Post, $"{BaseUrl}messages/send", token, new { raw }, ct)
            ?? throw new InvalidOperationException("Gmail answered an empty body.");
        return new SentMessage(sent.Id, sent.ThreadId ?? sent.Id);
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string url, string token, object? body, CancellationToken ct)
    {
        using HttpClient client = http.CreateClient(HttpClientName);
        using HttpRequestMessage request = new(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using HttpResponseMessage response = await client.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new InvalidOperationException("Gmail refused the access token. Connect Gmail again on the Connections page.");
        }

        if (!response.IsSuccessStatusCode)
        {
            // Never the body: it may echo the request.
            throw new InvalidOperationException($"Gmail answered {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        return await response.Content.ReadFromJsonAsync<T>(ct);
    }

    private sealed record MessageList(IReadOnlyList<MessageRef>? Messages);

    private sealed record MessageRef(string Id);

    private sealed record MessageResource(
        string Id,
        string? ThreadId,
        string? Snippet,
        string? InternalDate,
        Payload? Payload);

    private sealed record Payload(IReadOnlyList<Header>? Headers);

    private sealed record Header(string Name, string Value);

    private sealed record SendResponse(string Id, [property: JsonPropertyName("threadId")] string? ThreadId);
}
