using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class CustomFileTests
{
    const string Settings = "Roaming/MyTool/options.ini";

    static void Export(TestFolder t, params string[] paths)
    {
        foreach (var path in paths) t.Write("src", path, "source " + path);
        t.Pc("src").AddCustomFiles(paths.Select(path => t.At("src", path)));
        var files = t.Pc("src").Scan().Where(f => f.App == Catalog.CustomApp).ToList();
        Assert.True(files.Count == paths.Length, "Custom files missing after reopening catalog");
        Archive.Export(t.Zip, files);
    }

    [Fact]
    public void Forget()
    {
        using var t = new TestFolder();
        const string other = "Documents/MyTool/keys.cfg";
        Export(t, Settings, other);
        var src = t.Pc("src");
        var selection = src.Scan().Single(f => f.Path == t.At("src", Settings));
        src.ForgetCustomFile(selection.Key);
        var remaining = t.Pc("src").Scan().Single(f => f.App == Catalog.CustomApp);
        Assert.True(remaining.Path == t.At("src", other), "Removed the wrong custom entry");
        Assert.True(File.ReadAllText(selection.Path) == "source " + Settings, "Forgetting modified the source");
    }

    [Fact]
    public void Transfer()
    {
        using var t = new TestFolder();
        string[] paths = [Settings, "Local/MyTool/layout.json", "Documents/Мои игры/Профиль/keys.cfg"];
        Export(t, paths);
        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        foreach (var name in paths)
        {
            var path = t.At("dst", name);
            Assert.True(files.Any(f => f.Path == path), $"No proposed destination for {name}");
            Assert.True(!Directory.Exists(Path.GetDirectoryName(path)), "Preview created a directory");
        }
        dst.ApproveCustomFiles(files);
        var backup = Archive.Import(t.Zip, files, dst, t.Backups);
        Assert.True(backup == null, "First import backed up missing files");
        foreach (var name in paths) Assert.True(t.Read(name) == "source " + name, $"Wrong content for {name}");
    }

    [Fact]
    public void ApprovalAndRestore()
    {
        using var t = new TestFolder();
        Export(t, Settings);
        t.Write("dst", Settings, "original");
        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        Assert.True(t.Read(Settings) == "original" && !Directory.Exists(t.Backups), "Write before approval");

        dst.ApproveCustomFiles(files);
        var backup = Archive.Import(t.Zip, files, dst, t.Backups);
        Assert.True(File.Exists(backup) && t.Read(Settings) == "source " + Settings, "Missing backup or replacement");
        var saved = Archive.Read(backup!, dst);
        Assert.True(saved.Single().Path == t.At("dst", Settings), "Wrong backup destination");
        dst.ApproveCustomFiles(saved);
        Archive.Import(backup!, saved, dst, t.Backups);
        Assert.True(t.Read(Settings) == "original", "Custom backup did not restore original content");
    }

    [Fact]
    public void ManualFolder()
    {
        using var t = new TestFolder();
        const string external = "Other/Tool/options.ini";
        Export(t, external);
        var dst = t.Pc("dst");
        var file = Archive.Read(t.Zip, dst).Single();
        Assert.True(string.IsNullOrEmpty(file.Path), "External path was resolved automatically");
        Reject(() => Archive.Import(t.Zip, [file], dst, t.Backups));
        var folder = Directory.CreateDirectory(t.At("dst", "Chosen")).FullName;
        var chosen = dst.ChooseFolder(file, folder);
        Assert.True(chosen.Path == Path.Combine(folder, "options.ini"), "Incorrect manual destination");
        Reject(() => Archive.Import(t.Zip, [chosen], dst, t.Backups));
        Assert.True(!File.Exists(chosen.Path), "Choosing a folder implicitly approved the import");
        dst.ApproveCustomFiles([chosen]);
        Archive.Import(t.Zip, [chosen], dst, t.Backups);
        dst.RememberImports([chosen]);
        var reopened = t.Pc("dst");
        Assert.True(Archive.Read(t.Zip, reopened).Single().Path == chosen.Path, "Forgot manual destination");
        Assert.True(reopened.Scan().Single().Path == chosen.Path, "Imported file missing from next export");
        Assert.True(t.Read("Chosen/options.ini") == "source " + external, "Manual destination ignored");
        Assert.True(!File.Exists(t.At("dst", external)), "File written to original relative location");
    }

    [Fact]
    public void SteamLibrary()
    {
        using var t = new TestFolder();
        const string relative = "steamapps/common/TestGame/cfg/extra.cfg";
        var library = t.At("dst", "OtherLibrary").Replace(@"\", @"\\");
        t.Write("dst", "Steam/steamapps/libraryfolders.vdf", $"\"path\" \"{library}\"");
        t.Write("dst", "OtherLibrary/" + relative, "original");
        Export(t, "Steam/" + relative);
        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        Assert.True(files.Single().Path == t.At("dst", "OtherLibrary/" + relative), "Wrong Steam library");
        dst.ApproveCustomFiles(files);
        Archive.Import(t.Zip, files, dst, t.Backups);
        Assert.True(t.Read("OtherLibrary/" + relative) == "source Steam/" + relative, "Extra file missing");
    }

    [Fact]
    public void ForgedDestination()
    {
        using var t = new TestFolder();
        Export(t, Settings);
        t.Write("dst", Settings, "original");
        const string other = "Roaming/OtherTool/options.ini";
        t.Write("dst", other, "unrelated");
        var dst = t.Pc("dst");
        var file = Archive.Read(t.Zip, dst).Single();
        dst.ApproveCustomFiles([file]);
        var changed = file with { Path = t.At("dst", other) };
        Reject(() => Archive.Import(t.Zip, [changed], dst, t.Backups));
        Assert.True(t.Read(Settings) == "original" && t.Read(other) == "unrelated", "Path substitution succeeded");
    }
}
