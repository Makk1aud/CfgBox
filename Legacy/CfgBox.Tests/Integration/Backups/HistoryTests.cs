using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Backups;

[Trait("Category", "Integration")]
public sealed class HistoryTests
{
    private static string SaveBackup(string directory, Catalog catalog)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"CfgBox_2026-01-02_03-04-05_006_{Guid.NewGuid():N}.zip");
        Archive.Export(path, catalog.Scan());
        return path;
    }

    [Fact]
    public void ListBackups()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        t.Write("dst", "Roaming/obs-studio/global.ini", "OBS");
        var valid = SaveBackup(t.Backups, dst);
        var damaged = SaveBackup(t.Backups, dst);
        File.WriteAllText(damaged, "broken");
        var history = BackupHistory.List(t.Backups, dst);
        Assert.True(history.Count == 2, "Backup missing from history");
        var good = history.Single(b => b.Path == valid);
        Assert.True(good.Error is null && good.Size == new FileInfo(valid).Length &&
            good.ModifiedUtc == File.GetLastWriteTimeUtc(valid), "Incorrect backup metadata");
        Assert.True(good.Files.Count == 3 && good.Files.Count(f => f.App == "Visual Studio Code") == 2 &&
            good.Files.Single(f => f.App == "OBS Studio").Key == "global.ini", "Wrong backup contents");
        var bad = history.Single(b => b.Path == damaged);
        Assert.True(!string.IsNullOrWhiteSpace(bad.Error) && bad.Files.Count == 0, "Corruption not reported");
    }

    [Fact]
    public void DeleteBackup()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var selected = SaveBackup(t.Backups, dst);
        var other = SaveBackup(t.Backups, dst);
        var original = File.ReadAllBytes(other);
        BackupHistory.Delete(t.Backups, BackupHistory.List(t.Backups, dst).Single(b => b.Path == selected));
        Assert.True(!File.Exists(selected) && BackupHistory.List(t.Backups, dst).Single().Path == other,
            "Wrong backup deleted");
        Assert.True(original.SequenceEqual(File.ReadAllBytes(other)), "Other backup changed");
        t.CheckOriginals();
    }

    [Fact]
    public void OutsideBackup()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var inside = SaveBackup(t.Backups, dst);
        var sibling = t.Backups + "-other";
        var outside = SaveBackup(sibling, dst);
        var entry = BackupHistory.List(sibling, dst).Single();
        Reject(() => BackupHistory.Delete(t.Backups, entry));
        Assert.True(File.Exists(inside) && File.Exists(outside), "Deletion crossed the directory boundary");
        t.CheckOriginals();
    }

    [Fact]
    public void ChangedBackup()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var path = SaveBackup(t.Backups, dst);
        var backup = BackupHistory.List(t.Backups, dst).Single();
        File.AppendAllText(path, "changed");
        File.SetLastWriteTimeUtc(path, backup.ModifiedUtc);
        Reject(() => BackupHistory.Delete(t.Backups, backup));
        Assert.True(File.Exists(path), "Changed backup deleted");
        t.CheckOriginals();
    }
}
