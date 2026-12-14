using System.Globalization;

namespace Area.Core.Connectors;

public static class ParamTypes
{
    public const string String = "string";
    public const string Number = "number";
    public const string Time = "time";
    public const string DateTime = "datetime";

    public static bool Accepts(string type, string value) => type switch
    {
        Number => double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _),
        Time => TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        DateTime => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _),
        _ => true,
    };
}
