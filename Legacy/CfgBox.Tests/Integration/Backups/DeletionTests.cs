using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Backups;

[Trait("Category", "Integration")]
public sealed class DeletionTests
{
    [Fact]
    public void DeleteApp()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        t.Write("dst", "Roaming/obs-studio/global.ini", "OBS");
        t.Write("dst", "Roaming/Code/User/private.txt", "keep");
        var files = dst.Scan().Where(f => f.App == "Visual Studio Code").ToList();
        var backup = Archive.DeleteSettings("Visual Studio Code", files, dst, t.Backups);
        Assert.True(files.Count == 2 && files.All(f => !File.Exists(f.Path)), "Configs remain");
        Assert.True(t.Read("Roaming/obs-studio/global.ini") == "OBS" && t.Read("Roaming/Code/User/private.txt") == "keep", "Unrelated files changed");
        var saved = Archive.Read(backup, dst);
        Assert.True(saved.Count == 2, "Incomplete backup");
        Archive.Import(backup, saved, dst, t.Backups);
        t.CheckOriginals();
    }

    [Fact]
    public void DeleteOne()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
        var backup = Archive.DeleteConfig(file, dst, t.Backups);
        Assert.True(!File.Exists(file.Path), "Selected config remains");
        Assert.True(t.Read(TestFolder.Bindings) == "old bindings", "Neighbor changed during deletion");
        var saved = Archive.Read(backup, dst);
        Assert.True(saved.Single().Path == file.Path, "Backup must contain only the selected config");
        t.Write("dst", TestFolder.Bindings, "updated bindings");
        Archive.Import(backup, saved, dst, t.Backups);
        Assert.True(t.Read(TestFolder.Settings) == "old settings", "Original config was not restored");
        Assert.True(t.Read(TestFolder.Bindings) == "updated bindings", "Neighbor changed during restore");
    }

    [Fact]
    public void DeleteOneNoBackup()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
        File.WriteAllText(t.Backups, "blocked");
        Reject(() => Archive.DeleteConfig(file, dst, t.Backups));
        t.CheckOriginals();
    }

    [Fact]
    public void DeleteOneWrongPath()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
        var forged = file with { Path = t.At("dst", TestFolder.Bindings) };
        Reject(() => Archive.DeleteConfig(forged, dst, t.Backups));
        t.CheckOriginals();
    }

    [Fact]
    public void DeleteFailure()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var files = dst.Scan();
        Reject(() => Archive.DeleteSettings(files[0].App, [files[0]], dst, t.Backups));
        File.WriteAllText(t.Backups, "blocked");
        Reject(() => Archive.DeleteSettings(files[0].App, files, dst, t.Backups));
        t.CheckOriginals();
    }

    [Fact]
    public void DeleteLocked()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var files = dst.Scan();
        using (File.OpenRead(files[1].Path))
            Reject(() => Archive.DeleteSettings(files[0].App, files, dst, t.Backups));
        t.CheckOriginals();
        Assert.True(Archive.Read(Directory.GetFiles(t.Backups).Single(), dst).Count == 2, "Missing backup");
    }
}
