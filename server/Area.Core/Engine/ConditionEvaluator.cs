using System.Globalization;
using Area.Core.Templating;
using Area.Core.Workflows;

namespace Area.Core.Engine;

public static class ConditionEvaluator
{
    public static bool Evaluate(Condition condition, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> values)
    {
        var left = Template.Render(condition.Left, values);
        var right = Template.Render(condition.Right ?? string.Empty, values);

        return condition.Op switch
        {
            ConditionOperators.Equal => string.Equals(left, right, StringComparison.Ordinal),
            ConditionOperators.Contains => left.Contains(right, StringComparison.Ordinal),
            ConditionOperators.GreaterThan => Compare(left, right) > 0,
            ConditionOperators.LessThan => Compare(left, right) < 0,
            ConditionOperators.Exists => !string.IsNullOrWhiteSpace(left),
            _ => throw new InvalidOperationException($"Unknown operator '{condition.Op}'."),
        };
    }

    private static int? Compare(string left, string right) => TryNumber(left, out var l) && TryNumber(right, out var r) ? l.CompareTo(r) : null;

    private static bool TryNumber(string text, out double value) => double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
}
