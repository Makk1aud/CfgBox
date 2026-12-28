using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Archives;

internal static class ImportTests
{
    public static void Restore(TestFolder t)
    {
        var dst = t.PreparePair();
        var preview = Archive.Read(t.Zip, dst);
        var selected = preview.Single(f => f.Path == t.At("dst", TestFolder.Settings));
        t.CheckOriginals();
        var backup = Archive.Import(t.Zip, [selected], dst, t.Backups);
        Check(t.Read(TestFolder.Settings) == "new settings", "Selected file was not imported");
        Check(t.Read(TestFolder.Bindings) == "old bindings", "Unselected file was overwritten");
        Check(File.Exists(backup), "Backup missing");
        var saved = Archive.Read(backup!, dst);
        Check(saved.Single().Path == selected.Path, "Wrong backup contents");
        var next = Archive.Import(backup!, saved, dst, t.Backups);
        Check(next != backup && File.Exists(next) && File.Exists(backup), "Backup was reused");
        t.CheckOriginals();
    }

    public static void Create(TestFolder t)
    {
        t.Write("src", TestFolder.Settings, "тема");
        t.Export();
        var dst = t.Pc("dst");
        var backup = Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
        Check(backup is null && t.Read(TestFolder.Settings) == "тема", "Incorrect first import");
    }

    public static void Mixed(TestFolder t)
    {
        var dst = t.PreparePair();
        File.Delete(t.At("dst", TestFolder.Bindings));
        var backup = Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
        Check(t.Read(TestFolder.Settings) == "new settings" && t.Read(TestFolder.Bindings) == "new bindings",
            "Mixed import did not write all selected files");
        Check(backup != null && Archive.Read(backup, dst).Single().Path == t.At("dst", TestFolder.Settings),
            "Backup must contain only the original file");
    }

    public static void BackupFailure(TestFolder t)
    {
        var dst = t.PreparePair();
        var files = Archive.Read(t.Zip, dst);
        File.WriteAllText(t.Backups, "occupied");
        Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        t.CheckOriginals();
    }

    public static void Locked(TestFolder t)
    {
        var dst = t.PreparePair();
        var files = Archive.Read(t.Zip, dst);
        using (File.Open(files.Last().Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        t.CheckOriginals();
    }
}
