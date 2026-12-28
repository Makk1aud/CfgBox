using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class CatalogExpansionTests
{
    [Fact]
    public void Mods()
    {
        using var t = new TestFolder();
        const string game = "steamapps/common/Deadlock/game/citadel/";
        const string mod = "addons/Пак/skins/Pak01.VPK";
        t.Write("src", "Steam/" + game + mod, "new");
        t.Write("src", "Steam/" + game + "addons/plugin.dll", "excluded");
        t.Write("src", "Steam/" + game + "pak01_dir.vpk", "base game");
        var file = t.Pc("src").Scan().Single();
        Assert.True(file.Key == mod && file.App == "Deadlock", "Unexpected mod key");
        t.Export();

        var library = t.At("dst", "Library").Replace(@"\", @"\\");
        t.Write("dst", "Steam/steamapps/libraryfolders.vdf", $"\"path\" \"{library}\"");
        Directory.CreateDirectory(t.At("dst", "Library/" + game));
        var dst = t.Pc("dst");
        Assert.True(dst.Resolve("Deadlock", "addons/../base.vpk") == null, "Escaped addons");
        Assert.True(dst.Resolve("Deadlock", "addons/fake.vpk.exe") == null, "Accepted executable");
        var files = Archive.Read(t.Zip, dst);
        Archive.Import(t.Zip, files, dst, t.Backups);
        var target = "Library/" + game + mod;
        Assert.True(t.Read(target) == "new", "Missing nested mod");
        t.Write("dst", target, "old");
        var backup = Archive.Import(t.Zip, files, dst, t.Backups)!;
        Archive.Import(backup, Archive.Read(backup, dst), dst, t.Backups);
        Assert.True(t.Read(target) == "old", "Lost original mod");
    }

    [Fact]
    public void Profiles()
    {
        using var t = new TestFolder();
        string[] paths = [
            "Roaming/discord/settings.json",
            "Roaming/JetBrains/Rider2025.3/keymaps/My shortcuts.xml",
            "Roaming/JetBrains/Rider2026.1/options/editor.xml",
            "Local/FortniteGame/Saved/Config/WindowsClient/GameUserSettings.ini",
            "Documents/Overwatch/Settings/Settings_v0.ini"
        ];
        foreach (var path in paths) t.Write("src", path, path);
        t.Write("src", "Roaming/discord/Local Storage/leveldb/private.log", "excluded");
        t.Write("src", "Roaming/JetBrains/RiderOther/options/editor.xml", "excluded");
        t.Write("src", "Roaming/JetBrains/Rider2025.3/options/security.xml", "excluded");
        t.Export();
        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        Assert.True(files.Count == paths.Length, "Unexpected profile files");
        Archive.Import(t.Zip, files, dst, t.Backups);
        foreach (var path in paths) Assert.True(t.Read(path) == path, $"Missing {path}");
    }
}
