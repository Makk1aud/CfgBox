using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class DiscoveryIntegrityTests
{
    [Fact]
    public void Batch()
    {
        using var t = new TestFolder();
        var catalog = t.Pc("src");
        var paths = Enumerable.Range(0, 100).Select(i => $"Documents/Batch/{i}.ini").ToList();
        foreach (var path in paths) t.Write("src", path, "custom");
        var full = paths.Select(path => t.At("src", path)).ToList();
        catalog.AddCustomFiles(full);
        catalog.AddCustomFiles(full.Concat(full), "OBS Studio");
        var reopened = t.Pc("src");
        var files = reopened.Scan();
        Assert.True(files.Count == paths.Count && files.All(f => f.App == "OBS Studio"), "Batch reassign failed");
        foreach (var file in files) reopened.ForgetCustomFile(file.Key);
        Assert.True(reopened.Scan().Count == 0, "Duplicate entry survived removal");
    }

    [Fact]
    public void InvalidWatch()
    {
        using var t = new TestFolder();
        const string index = "Local/CfgBox/custom-files.json";
        t.Write("src", TestFolder.Settings, "settings");
        t.Write("src", "Documents/demo/test.cfg", "custom");
        var catalog = t.Pc("src");
        var root = t.At("src", "Documents/demo");
        foreach (var bad in new[] { "@watch/Local/demo", "@skip/broken", "@file/x", "@folder/y" })
        {
            var json = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string> { [bad] = root });
            t.Write("src", index, json);
            Assert.True(catalog.Scan().Single().Path == t.At("src", TestFolder.Settings), "Lost built-in config");
            Assert.True(catalog.ScanWarning != null, "Ignored corrupt index");
            Reject(() => catalog.AddCustomFolder(root));
            Assert.True(File.ReadAllText(t.At("src", index)) == json, "Overwrote invalid index");
        }
    }

    [Fact]
    public void ConflictingRules()
    {
        using var t = new TestFolder();
        const string definition = """
            {"name":"Demo","processes":[],"locations":[{"root":"Local","directory":"Demo",
            "files":[{"key":"sample.cfg","label":"Test"}]}]}
            """;
        foreach (var invalid in new[] {
            definition.Replace("Demo", Catalog.CustomApp),
            definition.Replace("sample.cfg", "@file/Demo/Local/sample.cfg"),
            definition.Replace("sample.cfg", "@folder/Demo/2/Local/demo/sample.cfg"),
            definition.Replace("\"root\":\"Local\"", "\"root\":\"Local\",\"root\":\"Roaming\"")
        })
        {
            t.Write("src", "rules/demo.json", invalid);
            Reject(() => new Catalog(t.At("src", "Roaming"), t.At("src", "Steam"),
                definitionsDirectory: t.At("src", "rules")));
        }
    }
}
