using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Archives;

[Trait("Category", "Integration")]
public sealed class ImportTests
{
    [Fact]
    public void Restore()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var preview = Archive.Read(t.Zip, dst);
        var selected = preview.Single(f => f.Path == t.At("dst", TestFolder.Settings));
        t.CheckOriginals();
        var backup = Archive.Import(t.Zip, [selected], dst, t.Backups);
        Assert.True(t.Read(TestFolder.Settings) == "new settings", "Selected file was not imported");
        Assert.True(t.Read(TestFolder.Bindings) == "old bindings", "Unselected file was overwritten");
        Assert.True(File.Exists(backup), "Backup missing");
        var saved = Archive.Read(backup!, dst);
        Assert.True(saved.Single().Path == selected.Path, "Wrong backup contents");
        var next = Archive.Import(backup!, saved, dst, t.Backups);
        Assert.True(next != backup && File.Exists(next) && File.Exists(backup), "Backup was reused");
        t.CheckOriginals();
    }

    [Fact]
    public void Create()
    {
        using var t = new TestFolder();
        t.Write("src", TestFolder.Settings, "тема");
        t.Export();
        var dst = t.Pc("dst");
        var backup = Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
        Assert.True(backup is null && t.Read(TestFolder.Settings) == "тема", "Incorrect first import");
    }

    [Fact]
    public void Mixed()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        File.Delete(t.At("dst", TestFolder.Bindings));
        var backup = Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
        Assert.True(t.Read(TestFolder.Settings) == "new settings" && t.Read(TestFolder.Bindings) == "new bindings",
            "Mixed import did not write all selected files");
        Assert.True(backup != null && Archive.Read(backup, dst).Single().Path == t.At("dst", TestFolder.Settings),
            "Backup must contain only the original file");
    }

    [Fact]
    public void BackupFailure()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var files = Archive.Read(t.Zip, dst);
        File.WriteAllText(t.Backups, "occupied");
        Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        t.CheckOriginals();
    }

    [Fact]
    public void Locked()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var files = Archive.Read(t.Zip, dst);
        using (File.Open(files.Last().Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        t.CheckOriginals();
    }
}
