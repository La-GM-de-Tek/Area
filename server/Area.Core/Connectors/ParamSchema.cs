namespace Area.Core.Connectors;

public sealed record ParamSchema(IReadOnlyList<ParamDefinition> Fields)
{
    public static readonly ParamSchema Empty = new([]);
}

public sealed record ParamDefinition(string Name, string Type, string Description, bool Required = true);
