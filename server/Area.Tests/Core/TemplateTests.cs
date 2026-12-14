using Area.Core.Templating;

namespace Area.Tests.Core;

public class TemplateTests
{
    private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Values = new()
    {
        ["trigger"] = new Dictionary<string, string> { ["city"] = "Paris", ["rain_mm"] = "1.5" },
    };

    [Fact]
    public void Replaces_references_with_the_values_of_earlier_nodes()
    {
        var text = Template.Render("Rain in {{ trigger.city }}: {{trigger.rain_mm}} mm", Values);

        Assert.Equal("Rain in Paris: 1.5 mm", text);
    }

    [Fact]
    public void Replaces_a_missing_value_with_nothing()
    {
        Assert.Equal("[]", Template.Render("[{{ trigger.unknown }}]", Values));
    }

    [Fact]
    public void Leaves_text_that_is_not_a_reference_untouched()
    {
        Assert.Equal("{{ city }} {single}", Template.Render("{{ city }} {single}", Values));
    }

    [Fact]
    public void Lists_valid_and_invalid_references()
    {
        var references = Template.References("{{ trigger.city }} and {{ oops }}");

        Assert.Collection(
            references,
            r => Assert.Equal(("trigger", "city"), (r.NodeId, r.Key)),
            r => Assert.False(r.IsValid));
    }
}
