using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Archives;

[Trait("Category", "Integration")]
public sealed class ArchiveRecoveryTests
{
    [Fact]
    public void ExpiredApproval()
    {
        using var t = new TestFolder();
        const string extra = "Documents/Presets/extra.ini";
        t.Write("src", extra, "new");
        t.Write("dst", extra, "original");
        t.Pc("src").AddCustomFiles([t.At("src", extra)]);
        t.Export();
        var dst = t.Pc("dst");
        var files = Archive.Read(t.Zip, dst);
        dst.ApproveCustomFiles(files);
        var invalid = files.Single() with { Path = t.At("dst", "wrong.ini") };
        Reject(() => Archive.Import(t.Zip, [invalid], dst, t.Backups));
        Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        Assert.True(t.Read(extra) == "original", "A rejected operation left a reusable approval");
        dst.ApproveCustomFiles(files);
        Archive.Import(t.Zip, files, dst, t.Backups);
        Assert.True(t.Read(extra) == "new", "Retry after fresh approval failed");
    }

    [Fact]
    public void MixedRollback()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        const string last = "Roaming/obs-studio/global.ini";
        t.Write("src", last, "new OBS");
        t.Write("dst", last, "original OBS");
        File.Delete(t.At("dst", TestFolder.Bindings));
        var ordered = t.Pc("src").Scan().OrderBy(f => f.App == "OBS Studio").ToList();
        Archive.Export(t.Zip, ordered);
        var files = Archive.Read(t.Zip, dst);
        using (File.OpenRead(t.At("dst", last)))
            Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        Assert.True(t.Read(TestFolder.Settings) == "old settings" && t.Read(last) == "original OBS",
            "A failed batch left a replacement behind");
        Assert.True(!File.Exists(t.At("dst", TestFolder.Bindings)), "New file not removed by rollback");
        var backup = Directory.GetFiles(t.Backups, "*.zip").Single();
        Assert.True(Archive.Read(backup, dst).Count == 2, "Mixed backup must contain the two originals");
    }

    [Fact]
    public void PreserveLaterEdit()
    {
        using var t = new TestFolder();
        t.Write("dst", TestFolder.Settings, "external edit");
        var file = t.Pc("dst").Scan().Single();
        var original = file.Path + ".old";
        File.WriteAllText(original, "original");
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("import"u8));
        foreach (var undo in new[] { original, null })
        {
            var change = new FileTransaction.Change(file, file.Path + ".tmp", undo, hash);
            var failures = FileTransaction.RollBack([change], 1);
            Assert.True(failures.Single() == file.Path, "Rollback conflict was not reported");
            Assert.True(File.ReadAllText(file.Path) == "external edit", "Lost external edit");
            Assert.True(File.ReadAllText(original) == "original", "Lost original");
        }
    }

    [Fact]
    public void RestoreBackup()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var service = new ImportService(dst, t.Backups);
        var backup = service.Execute(service.CreatePlan(t.Zip, Archive.Read(t.Zip, dst)))!;
        var entry = BackupHistory.List(t.Backups, dst).Single();
        Reject(() => service.CreatePlan(backup, entry.Files));
        var selected = Archive.Read(backup, dst).Single(f => f.Path == t.At("dst", TestFolder.Settings));
        var undo = service.Execute(service.CreatePlan(backup, [selected]))!;
        Assert.True(t.Read(TestFolder.Settings) == "old settings" && t.Read(TestFolder.Bindings) == "new bindings",
            "History restore changed a file outside the selection");
        Assert.True(Archive.Read(undo, dst).Single().Path == selected.Path, "Wrong undo snapshot");
        service.Execute(service.CreatePlan(undo, Archive.Read(undo, dst)));
        Assert.True(t.Read(TestFolder.Settings) == "new settings", "Undo after selective restore failed");
    }
}
