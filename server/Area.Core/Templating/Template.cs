using System.Text.RegularExpressions;

namespace Area.Core.Templating;

public sealed record TemplateReference(string Text, string? NodeId, string? Key)
{
    public bool IsValid => NodeId is not null && Key is not null;
}

public static partial class Template
{
    public static IReadOnlyList<TemplateReference> References(string text) => [.. Placeholder().Matches(text).Select(Parse)];

    public static string Render(string text, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> values) =>
        Placeholder().Replace(text, match => Parse(match) switch
        {
            { NodeId: { } node, Key: { } key } => values.TryGetValue(node, out var outputs) && outputs.TryGetValue(key, out var value) ? value : string.Empty,
            _ => match.Value,
        });

    public static IReadOnlyDictionary<string, string> Render(
        IReadOnlyDictionary<string, string> parameters,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> values) =>
        parameters.ToDictionary(p => p.Key, p => Render(p.Value, values), StringComparer.Ordinal);

    private static TemplateReference Parse(Match match)
    {
        var reference = Reference().Match(match.Groups[1].Value);
        return reference.Success
            ? new(match.Value, reference.Groups[1].Value, reference.Groups[2].Value)
            : new(match.Value, null, null);
    }

    [GeneratedRegex(@"\{\{(.*?)\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^\s*([A-Za-z0-9_]+)\.([A-Za-z0-9_]+)\s*$")]
    private static partial Regex Reference();
}
