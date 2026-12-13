# How to contribute

How to add a Service, an Action, a REAction or a workflow node to AREA.

| Word | In the code |
| --- | --- |
| Service | `IConnector` |
| Action | `ITrigger` |
| REAction | `IReaction` |

All three are in `server/Area.Core/Connectors/`. A connector lives in its own folder, `server/Area.Server/Connectors/<Service>/`, like `Connectors/Timer/`.

Ids (`Id`, parameter names, outputs) are `snake_case` and unique: `ConnectorRegistry` throws an error if a Service id is used twice, or if a Service declares the same Action or REAction id twice.

## Add a Service

1. Create `server/Area.Server/Connectors/Example/ExampleConnector.cs`:

```csharp
using Area.Core.Connectors;

namespace Area.Server.Connectors.Example;

public sealed class ExampleConnector : IConnector
{
    public string Id => "example";

    public AuthKind Auth => AuthKind.None;

    public IReadOnlyList<ITrigger> Triggers { get; } = [new SomethingHappenedTrigger()];

    public IReadOnlyList<IReaction> Reactions { get; } = [new DoSomethingReaction()];
}
```

`Auth` is `AuthKind.None` for a service without an account, or `AuthKind.OAuth2` when the user must link their account: the token is then given in `ctx.AccessToken`.

2. Register it in `server/Area.Server/Program.cs`:

```csharp
builder.Services
    .AddConnectorRegistry()
    .AddConnector<TimerConnector>()
    .AddConnector<ExampleConnector>();
```

The connector is created by dependency injection: its constructor can take services such as `TimeProvider`.

## Add an Action

`PollAsync` returns the events that happened since `ctx.Cursor`, and the cursor to use next time. Each event has an `ExternalId` that must be unique for the trigger: an event already seen is ignored.

```csharp
using Area.Core.Connectors;

namespace Area.Server.Connectors.Example;

public sealed class SomethingHappenedTrigger : ITrigger
{
    public string Id => "something_happened";

    public string Description => "Fires when something happens.";

    public ParamSchema Params { get; } = new([new ParamDefinition("name", "string", "What to watch.")]);

    public IReadOnlyList<string> Outputs { get; } = ["name"];

    public Task<PollResult> PollAsync(TriggerContext ctx, CancellationToken ct)
    {
        var outputs = new Dictionary<string, string> { ["name"] = ctx.Params["name"] };
        return Task.FromResult(new PollResult([new TriggerEvent("event-1", outputs)], "event-1"));
    }
}
```

## Add a REAction

`ExecuteAsync` runs the reaction and returns the values declared in `Outputs`. `ctx.IdempotencyKey` is the same for every retry of the same node in a run: send it to the service when it supports it, so a retry does not act twice.

```csharp
using Area.Core.Connectors;

namespace Area.Server.Connectors.Example;

public sealed class DoSomethingReaction : IReaction
{
    public string Id => "do_something";

    public string Description => "Does something.";

    public ParamSchema Params { get; } = new([new ParamDefinition("text", "string", "Text to send.")]);

    public IReadOnlyList<string> Outputs { get; } = ["result"];

    public Task<NodeOutput> ExecuteAsync(ReactionContext ctx, CancellationToken ct) =>
        Task.FromResult(new NodeOutput(new Dictionary<string, string> { ["result"] = ctx.Params["text"] }));
}
```

## Check

1. Start the server and open `GET /about.json`: the Service, its Actions and REActions appear with their parameters. No other catalogue to update.
2. Add tests in `server/Area.Tests/`.
3. Run the CI checks from `server/`:

```sh
dotnet build -warnaserror
dotnet format --verify-no-changes
dotnet test
```

## Add a workflow node

To complete when the workflow engine is implemented.
