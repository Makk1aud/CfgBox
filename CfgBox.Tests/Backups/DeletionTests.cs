using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Backups;

internal static class DeletionTests
{
    public static void DeleteApp(TestFolder t)
    {
        var dst = t.PreparePair();
        t.Write("dst", "Roaming/obs-studio/global.ini", "OBS");
        t.Write("dst", "Roaming/Code/User/private.txt", "keep");
        var files = dst.Scan().Where(f => f.App == "Visual Studio Code").ToList();
        var backup = Archive.DeleteSettings("Visual Studio Code", files, dst, t.Backups);
        Check(files.Count == 2 && files.All(f => !File.Exists(f.Path)), "Configs remain");
        Check(t.Read("Roaming/obs-studio/global.ini") == "OBS" && t.Read("Roaming/Code/User/private.txt") == "keep", "Unrelated files changed");
        var saved = Archive.Read(backup, dst);
        Check(saved.Count == 2, "Incomplete backup");
        Archive.Import(backup, saved, dst, t.Backups);
        t.CheckOriginals();
    }

    public static void DeleteOne(TestFolder t)
    {
        var dst = t.PreparePair();
        var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
        var backup = Archive.DeleteConfig(file, dst, t.Backups);
        Check(!File.Exists(file.Path), "Selected config remains");
        Check(t.Read(TestFolder.Bindings) == "old bindings", "Neighbor changed during deletion");
        var saved = Archive.Read(backup, dst);
        Check(saved.Single().Path == file.Path, "Backup must contain only the selected config");
        t.Write("dst", TestFolder.Bindings, "updated bindings");
        Archive.Import(backup, saved, dst, t.Backups);
        Check(t.Read(TestFolder.Settings) == "old settings", "Original config was not restored");
        Check(t.Read(TestFolder.Bindings) == "updated bindings", "Neighbor changed during restore");
    }

    public static void DeleteOneNoBackup(TestFolder t)
    {
        var dst = t.PreparePair();
        var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
        File.WriteAllText(t.Backups, "blocked");
        Reject(() => Archive.DeleteConfig(file, dst, t.Backups));
        t.CheckOriginals();
    }

    public static void DeleteOneWrongPath(TestFolder t)
    {
        var dst = t.PreparePair();
        var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
        var forged = file with { Path = t.At("dst", TestFolder.Bindings) };
        Reject(() => Archive.DeleteConfig(forged, dst, t.Backups));
        t.CheckOriginals();
    }

    public static void DeleteFailure(TestFolder t)
    {
        var dst = t.PreparePair();
        var files = dst.Scan();
        Reject(() => Archive.DeleteSettings(files[0].App, [files[0]], dst, t.Backups));
        File.WriteAllText(t.Backups, "blocked");
        Reject(() => Archive.DeleteSettings(files[0].App, files, dst, t.Backups));
        t.CheckOriginals();
    }

    public static void DeleteLocked(TestFolder t)
    {
        var dst = t.PreparePair();
        var files = dst.Scan();
        using (File.OpenRead(files[1].Path))
            Reject(() => Archive.DeleteSettings(files[0].App, files, dst, t.Backups));
        t.CheckOriginals();
        Check(Archive.Read(Directory.GetFiles(t.Backups).Single(), dst).Count == 2, "Missing backup");
    }
}
