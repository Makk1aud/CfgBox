using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class DiscoveryTests
{
    [Fact]
    public void CorruptIndex()
    {
        using var t = new TestFolder();
        const string index = "Local/CfgBox/custom-files.json";
        const string extra = "Documents/extra.cfg";
        t.Write("src", TestFolder.Settings, "settings");
        t.Write("src", extra, "extra");
        var catalog = t.Pc("src");

        foreach (var broken in new[] { "{", "null", "[]", """{"Local/item":null}""", """{"Local/item":"relative"}""" })
        {
            t.Write("src", index, broken);
            var file = catalog.Scan().Single();
            Assert.True(file.Path == t.At("src", TestFolder.Settings), "Built-in file missing");
            Assert.True(!string.IsNullOrEmpty(catalog.ScanWarning), "Missing warning about the corrupt index");
            Reject(() => catalog.AddCustomFiles([t.At("src", extra)]));
            Assert.True(File.ReadAllText(t.At("src", index)) == broken, "Corrupt index was overwritten");
        }

        t.Write("src", index, "{}");
        Assert.True(catalog.Scan().Count == 1 && catalog.ScanWarning == null, "Warning after repair");
        catalog.AddCustomFiles([t.At("src", extra)]);
        Assert.True(catalog.Scan().Any(f => f.Path == t.At("src", extra)), "Cannot add files after repair");
    }
}
