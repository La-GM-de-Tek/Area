namespace Area.Core.Workflows;

public sealed record Workflow(
    TriggerNode Trigger,
    IReadOnlyList<ReactionNode> Main,
    Condition? Condition,
    IReadOnlyList<ReactionNode> Then,
    IReadOnlyList<ReactionNode> Else)
{
    public const string TriggerId = "trigger";
    public const string ConditionId = "condition";
}

public sealed record TriggerNode(string Type, IReadOnlyDictionary<string, string> Params);

public sealed record ReactionNode(string Id, string Type, IReadOnlyDictionary<string, string> Params);

public sealed record Condition(string Left, string Op, string? Right);

public static class Branches
{
    public const string Main = "main";
    public const string Then = "then";
    public const string Else = "else";
}

public static class ConditionOperators
{
    public const string Equal = "equals";
    public const string Contains = "contains";
    public const string GreaterThan = "gt";
    public const string LessThan = "lt";
    public const string Exists = "exists";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { Equal, Contains, GreaterThan, LessThan, Exists };
}
