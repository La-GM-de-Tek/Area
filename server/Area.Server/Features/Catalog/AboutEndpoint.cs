using System.Text.Json.Serialization;
using Area.Core.Connectors;

namespace Area.Server.Features.Catalog;

public static class AboutEndpoint
{
    public static IEndpointRouteBuilder MapAbout(this IEndpointRouteBuilder app)
    {
        app.MapGet("/about.json", Handle)
            .WithName("GetAbout")
            .WithTags("Catalog");
        return app;
    }

    private static AboutResponse Handle(HttpContext http, ConnectorRegistry registry, TimeProvider clock) =>
        new(
            new ClientInfo(ClientHost(http)),
            new ServerInfo(
                clock.GetUtcNow().ToUnixTimeSeconds(),
                [.. registry.All.Select(ToDto)]));

    private static string ClientHost(HttpContext http) =>
        http.Connection.RemoteIpAddress switch
        {
            null => "unknown",
            { IsIPv4MappedToIPv6: true } ip => ip.MapToIPv4().ToString(),
            var ip => ip.ToString(),
        };

    private static ServiceDto ToDto(IConnector connector) =>
        new(
            connector.Id,
            connector.Auth == AuthKind.OAuth2 ? "oauth2" : "none",
            [.. connector.Triggers.Select(t => ToDto(t.Id, t.Description, t.Params, t.Outputs))],
            [.. connector.Reactions.Select(r => ToDto(r.Id, r.Description, r.Params, r.Outputs))]);

    private static ComponentDto ToDto(string id, string description, ParamSchema schema, IReadOnlyList<string> outputs) =>
        new(
            id,
            description,
            [.. schema.Fields.Select(f => new ParameterDto(f.Name, f.Type, f.Description, f.Required))],
            outputs);
}

public sealed record AboutResponse(ClientInfo Client, ServerInfo Server);

public sealed record ClientInfo(string Host);

public sealed record ServerInfo(
    [property: JsonPropertyName("current_time")] long CurrentTime,
    IReadOnlyList<ServiceDto> Services);

/// <param name="Auth"><c>oauth2</c> when the user must connect the service (<c>/connections</c>) before using it, else <c>none</c>.</param>
public sealed record ServiceDto(string Name, string Auth, IReadOnlyList<ComponentDto> Actions, IReadOnlyList<ComponentDto> Reactions);

public sealed record ComponentDto(
    string Name,
    string Description,
    IReadOnlyList<ParameterDto> Parameters,
    IReadOnlyList<string> Outputs);

public sealed record ParameterDto(string Name, string Type, string Description, bool Required);
