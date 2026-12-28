using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class ConfigurationTests
{
    const string Definition = """
        {
          "name": "Demo",
          "processes": [],
          "locations": [{
            "root": "Roaming",
            "directory": "Demo/User",
            "files": [{ "key": "prefs.ini", "label": "Параметры" }]
          }]
        }
        """;

    static Catalog Load(TestFolder t, string pc) => new(t.At(pc, "Roaming"), t.At(pc, "Steam"),
        _ => false, t.At(pc, "definitions"));

    [Fact]
    public void MoveRoot()
    {
        using var t = new TestFolder();
        t.Write("src", "definitions/demo.json", Definition);
        t.Write("src", "Roaming/Demo/User/prefs.ini", "custom settings");
        t.Write("src", "Roaming/Demo/User/private.ini", "private");
        var source = Load(t, "src").Scan().Single();
        Assert.True(source.App == "Demo" && source.Key == "prefs.ini", "Custom mapping ignored");
        Archive.Export(t.Zip, [source]);

        t.Write("dst", "definitions/demo.json", Definition.Replace("Demo/User", "Other/Profile"));
        var dst = Load(t, "dst");
        var files = Archive.Read(t.Zip, dst);
        Archive.Import(t.Zip, files, dst, t.Backups);
        Assert.True(t.Read("Roaming/Other/Profile/prefs.ini") == "custom settings", "Did not use destination rule");
        Assert.True(!File.Exists(t.At("dst", "Roaming/Demo/User/prefs.ini")), "Used source mapping");
    }

    [Fact]
    public void RejectInvalidRules()
    {
        using var t = new TestFolder();
        foreach (var invalid in new[] { "../Outside", "C:/Outside", "Bad:stream", "NUL", "//server/share" })
        {
            t.Write("src", "definitions/demo.json", Definition.Replace("Demo/User", invalid));
            Reject(() => Load(t, "src"));
        }
        foreach (var invalid in new[] { "../prefs.ini", "{unknown}.ini", "*.ini", "bad/../../x" })
        {
            t.Write("src", "definitions/demo.json", Definition.Replace("prefs.ini", invalid));
            Reject(() => Load(t, "src"));
        }
        t.Write("src", "definitions/demo.json", Definition);
        t.Write("src", "definitions/duplicate.json", Definition);
        Reject(() => Load(t, "src"));
    }

    [Fact]
    public void RejectCompanionCollision()
    {
        using var t = new TestFolder();
        const string rules = """
            { "key": "prefs.ini", "label": "Preferences", "companion": ".bak", "companionLabel": "Backup" },
            { "key": "PREFS.ini.bak", "label": "Duplicate" }
            """;
        var definition = Definition.Replace("""{ "key": "prefs.ini", "label": "Параметры" }""", rules);
        t.Write("src", "definitions/demo.json", definition);
        Reject(() => Load(t, "src"));
    }

    [Fact]
    public void ExistingKeys()
    {
        using var t = new TestFolder();
        var catalog = t.Pc("dst");
        Directory.CreateDirectory(t.At("dst", "Steam/userdata/456"));
        var cases = new (string App, string Key, string Root)[]
        {
            ("OBS Studio", "basic/profiles/Main/basic.ini", "Roaming/obs-studio"),
            ("OBS Studio", "basic/scenes/Main.json.bak", "Roaming/obs-studio"),
            ("Counter-Strike 2", "userdata/456/730/local/cfg/cs2_user_convars_12_slot3.vcfg", "Steam"),
            ("Minecraft", "optionsof.txt", "Roaming/.minecraft"),
            ("Visual Studio Code", "settings.json", "Roaming/Code/User")
        };
        foreach (var (app, key, root) in cases)
            Assert.True(catalog.Resolve(app, key)?.Path == t.At("dst", root + "/" + key), $"Old key failed: {key}");
        Assert.True(catalog.Resolve("OBS Studio", "basic/profiles/Test/service.json") == null, "Matched private file");
        Assert.True(catalog.Resolve("Counter-Strike 2", "userdata/456/730/local/cfg/cs2_user_keys_x_slot0.vcfg") == null,
            "Matched invalid slot");
    }

    [Fact]
    public void Library()
    {
        using var t = new TestFolder();
        var library = t.At("src", "Library").Replace(@"\", @"\\");
        t.Write("src", "Steam/steamapps/libraryfolders.vdf", $"\"path\" \"{library}\"");
        const string file = "Library/steamapps/common/Counter-Strike Global Offensive/game/csgo/cfg/autoexec.cfg";
        t.Write("src", file, "bind");
        Assert.True(t.Pc("src").Scan().Single().Path == t.At("src", file), "Secondary library not found");
    }
}
