using Area.Core.Connectors;
using Area.Server.Connectors.Console;
using Microsoft.Extensions.Logging;

namespace Area.Tests.Connectors;

public class PrintReactionTests
{
    [Fact]
    public async Task Prints_the_message_and_returns_it()
    {
        var logger = new ListLogger();
        var parameters = new Dictionary<string, string> { ["message"] = "Rain in Paris" };

        var output = await new PrintReaction(logger).ExecuteAsync(new ReactionContext(parameters, null, "run:node"), default);

        Assert.Equal("[console.print] Rain in Paris", Assert.Single(logger.Messages));
        Assert.Equal("Rain in Paris", output.Values["message"]);
    }

    private sealed class ListLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}
