using Area.Core.Connectors;

namespace Area.Server.Connectors.Console;

public sealed partial class PrintReaction(ILogger logger) : IReaction
{
    public string Id => "print";

    public string Description => "Prints a message in the server console.";

    public ParamSchema Params { get; } = new([
        new ParamDefinition("message", ParamTypes.String, "Text to print. Can use {{ trigger.key }}."),
    ]);

    public IReadOnlyList<string> Outputs { get; } = ["message"];

    public Task<NodeOutput> ExecuteAsync(ReactionContext ctx, CancellationToken ct)
    {
        var message = ctx.Params["message"];
        Print(logger, message);
        return Task.FromResult(new NodeOutput(new Dictionary<string, string> { ["message"] = message }));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[console.print] {Message}")]
    private static partial void Print(ILogger logger, string message);
}
