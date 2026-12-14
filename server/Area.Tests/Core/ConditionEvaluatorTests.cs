using Area.Core.Engine;
using Area.Core.Workflows;

namespace Area.Tests.Core;

public class ConditionEvaluatorTests
{
    private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Values = new()
    {
        ["trigger"] = new Dictionary<string, string> { ["title"] = "bug: crash", ["temp"] = "-2.5", ["empty"] = "" },
    };

    [Theory]
    [InlineData("{{ trigger.title }}", "equals", "bug: crash", true)]
    [InlineData("{{ trigger.title }}", "equals", "bug", false)]
    [InlineData("{{ trigger.title }}", "contains", "bug", true)]
    [InlineData("{{ trigger.title }}", "contains", "Bug", false)]
    [InlineData("{{ trigger.temp }}", "lt", "0", true)]
    [InlineData("{{ trigger.temp }}", "gt", "0", false)]
    [InlineData("{{ trigger.title }}", "gt", "0", false)]
    [InlineData("{{ trigger.title }}", "exists", null, true)]
    [InlineData("{{ trigger.empty }}", "exists", null, false)]
    [InlineData("{{ trigger.missing }}", "exists", null, false)]
    public void Evaluates_each_operator(string left, string op, string? right, bool expected)
    {
        Assert.Equal(expected, ConditionEvaluator.Evaluate(new Condition(left, op, right), Values));
    }
}
