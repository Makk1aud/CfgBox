using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class CustomFolderTests
{
    const string Root = "Documents/Мои пресеты";
    const string Pubg = "Local/TslGame/Saved/Config/WindowsNoEditor/";

    [Fact]
    public void RefreshAndForget()
    {
        using var t = new TestFolder();
        const string first = Root + "/layout.ini";
        const string second = Root + "/nested/layout.ini";
        t.Write("src", first, "first");
        t.Pc("src").AddCustomFolder(t.At("src", Root));
        var src = t.Pc("src");
        var entry = src.Scan().Single();
        Assert.True(entry.IsCustom && entry.App == Catalog.CustomApp && entry.FolderKey != null, "Missing folder group");

        t.Write("src", second, "second");
        var files = src.Scan();
        Assert.True(files.Count == 2 && files.All(f => f.FolderKey == entry.FolderKey), "New nested file missing");
        src.ForgetCustomFile(entry.Key);
        var reopened = t.Pc("src");
        Assert.True(reopened.Scan().Single().Path == t.At("src", second), "File exclusion affected another path");
        reopened.ForgetCustomFolder(entry.FolderKey!);
        Assert.True(t.Pc("src").Scan().Count == 0, "Forgotten folder returned");
        Assert.True(File.ReadAllText(t.At("src", first)) == "first" && File.ReadAllText(t.At("src", second)) == "second",
            "Forgetting modified source files");
    }

    [Fact]
    public void Relocate()
    {
        using var t = new TestFolder();
        t.Write("src", Root + "/layout.ini", "base");
        t.Write("src", Root + "/Профили/User/layout.ini", "nested");
        t.Pc("src").AddCustomFolder(t.At("src", Root), "PUBG");
        t.Export();

        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        Assert.True(files.Count == 2 && files.All(f => f.App == "PUBG" && f.IsCustom && f.FolderKey != null),
            "Folder association missing from archive");
        var root = Directory.CreateDirectory(t.At("dst", "Chosen")).FullName;
        var nested = files.Single(f => f.Path == t.At("dst", Root + "/Профили/User/layout.ini"));
        var chosen = dst.ChooseFolder(nested, root);
        var other = dst.RefreshDestination(files.Single(f => f.Key != nested.Key));
        Assert.True(chosen.Path == t.At("dst", "Chosen/Профили/User/layout.ini") &&
            other.Path == t.At("dst", "Chosen/layout.ini"), "Moving the group lost its relative paths");
        Config[] selected = [chosen, other];
        dst.ApproveCustomFiles(selected);
        Archive.Import(t.Zip, selected, dst, t.Backups);
        dst.RememberImports(selected);
        Assert.True(t.Read("Chosen/layout.ini") == "base" && t.Read("Chosen/Профили/User/layout.ini") == "nested",
            "Same-named files collided after relocation");
        var restored = t.Pc("dst").Scan();
        Assert.True(restored.Count == 2 && restored.All(f => f.App == "PUBG" && f.IsCustom && f.FolderKey != null),
            "Imported folder lost its app or group");
    }

    [Fact]
    public void AttachedFile()
    {
        using var t = new TestFolder();
        const string extra = "Roaming/Presets/extra.ini";
        t.Write("src", extra, "custom");
        t.Pc("src").AddCustomFiles([t.At("src", extra)], "PUBG");
        t.Export();
        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        var file = files.Single();
        Assert.True(file.IsCustom && file.App == "PUBG" && file.FolderKey == null, "Unexpected file association");
        dst.ApproveCustomFiles(files);
        Archive.Import(t.Zip, files, dst, t.Backups);
        dst.RememberImports(files);
        var imported = t.Pc("dst").Scan().Single();
        Assert.True(imported.App == "PUBG" && imported.IsCustom && t.Read(extra) == "custom",
            "Imported custom file lost its app");
    }

    [Fact]
    public void BuiltInAndDeletion()
    {
        using var t = new TestFolder();
        t.Write("dst", Pubg + "Input.ini", "built-in");
        t.Write("dst", Pubg + "extra.ini", "custom");
        t.Write("dst", Root + "/single.cfg", "single");
        var dst = t.Pc("dst");
        dst.AddCustomFolder(t.At("dst", Pubg), "PUBG");
        dst.AddCustomFiles([t.At("dst", Root + "/single.cfg")], "PUBG");
        var files = dst.Scan().Where(f => f.App == "PUBG").ToList();
        var standard = files.Single(f => f.Path == t.At("dst", Pubg + "Input.ini"));
        Assert.True(!standard.IsCustom && files.Count == 3 && files.Count(f => f.IsCustom) == 2,
            "Folder duplicated or masked a built-in file");
        var zip = Archive.DeleteSettings("PUBG", [standard], dst, t.Backups);
        Assert.True(!File.Exists(standard.Path) && Archive.Read(zip, dst).Single().Key == standard.Key,
            "App deletion included custom files in the backup");
        Assert.True(t.Read(Pubg + "extra.ini") == "custom" && t.Read(Root + "/single.cfg") == "single",
            "App deletion removed attached files");
    }
}
