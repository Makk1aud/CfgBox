using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Applications;

internal static class DiscoveryTests
{
    public static void CorruptIndex(TestFolder t)
    {
        const string index = "Local/CfgBox/custom-files.json";
        const string extra = "Documents/extra.cfg";
        t.Write("src", TestFolder.Settings, "settings");
        t.Write("src", extra, "extra");
        var catalog = t.Pc("src");

        foreach (var broken in new[] { "{", "null", "[]", """{"Local/item":null}""", """{"Local/item":"relative"}""" })
        {
            t.Write("src", index, broken);
            var file = catalog.Scan().Single();
            Check(file.Path == t.At("src", TestFolder.Settings), "Built-in file missing");
            Check(!string.IsNullOrEmpty(catalog.ScanWarning), "Missing warning about the corrupt index");
            Reject(() => catalog.AddCustomFiles([t.At("src", extra)]));
            Check(File.ReadAllText(t.At("src", index)) == broken, "Corrupt index was overwritten");
        }

        t.Write("src", index, "{}");
        Check(catalog.Scan().Count == 1 && catalog.ScanWarning == null, "Warning after repair");
        catalog.AddCustomFiles([t.At("src", extra)]);
        Check(catalog.Scan().Any(f => f.Path == t.At("src", extra)), "Cannot add files after repair");
    }
}
