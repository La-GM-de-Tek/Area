using System.Text.Json;
using System.Text.RegularExpressions;
using Area.Tests.Features;
using YamlDotNet.RepresentationModel;

namespace Area.Tests.Contract;

/// <summary>
/// docs/openapi.yaml is written first (design-first): every route the server serves must be declared there,
/// with the same method. Routes declared but not implemented yet are allowed.
/// </summary>
public partial class OpenApiContractTests(AboutEndpointTests.Factory factory) : IClassFixture<AboutEndpointTests.Factory>
{
    private static readonly string[] HttpMethods = ["get", "put", "post", "delete", "options", "head", "patch", "trace"];

    [Fact]
    public async Task Every_served_route_is_declared_in_docs_openapi_yaml()
    {
        var served = await ServedOperations();
        var declared = DeclaredOperations();

        Assert.NotEmpty(served);
        var undeclared = served.Except(declared).Order().ToList();
        Assert.True(
            undeclared.Count == 0,
            "Routes served but missing from docs/openapi.yaml (declare them there first):\n  " + string.Join("\n  ", undeclared));
    }

    private async Task<HashSet<string>> ServedOperations()
    {
        var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return
        [
            .. json.RootElement.GetProperty("paths").EnumerateObject()
                .SelectMany(path => path.Value.EnumerateObject()
                    .Where(op => HttpMethods.Contains(op.Name))
                    .Select(op => Key(op.Name, path.Name))),
        ];
    }

    private static HashSet<string> DeclaredOperations()
    {
        var yaml = new YamlStream();
        using (var reader = File.OpenText(Path.Combine(AppContext.BaseDirectory, "Contract", "openapi.yaml")))
        {
            yaml.Load(reader);
        }

        var root = (YamlMappingNode)yaml.Documents[0].RootNode;
        var paths = (YamlMappingNode)root.Children[new YamlScalarNode("paths")];
        return
        [
            .. paths.Children.SelectMany(path => ((YamlMappingNode)path.Value).Children.Keys
                .Select(key => ((YamlScalarNode)key).Value!)
                .Where(HttpMethods.Contains)
                .Select(method => Key(method, ((YamlScalarNode)path.Key).Value!))),
        ];
    }

    // GET /workflows/{id} and GET /workflows/{workflowId} are the same route.
    private static string Key(string method, string path) =>
        $"{method.ToUpperInvariant()} {RouteParameter().Replace(path, "{}")}";

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex RouteParameter();
}
