using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Archives;

internal static class ImportPlanTests
{
    public static void Snapshot(TestFolder t)
    {
        var dst = t.PreparePair();
        var service = new ImportService(dst, t.Backups);
        var selected = Archive.Read(t.Zip, dst).Where(f => f.Key == "settings.json").ToList();
        var plan = service.CreatePlan(t.Zip, selected);
        selected.Clear();
        Check(plan.Files.Count == 1 && plan.CustomFiles.Count == 0 && plan.ReplacementCount == 1,
            "The plan retained mutable selection state");
        t.CheckOriginals();
        Check(!Directory.Exists(t.Backups), "Preview created a backup");
        var backup = service.Execute(plan);
        Check(File.Exists(backup) && t.Read(TestFolder.Settings) == "new settings" &&
            t.Read(TestFolder.Bindings) == "old bindings", "Unexpected import result");
        Reject(() => service.Execute(plan));
    }

    public static void Approval(TestFolder t)
    {
        const string extra = "Documents/Tool/prefs.ini";
        t.Write("src", extra, "manual");
        t.Pc("src").AddCustomFiles([t.At("src", extra)]);
        t.Export();
        var dst = t.Pc("dst");
        var service = new ImportService(dst, t.Backups);
        var files = Archive.Read(t.Zip, dst);
        var plan = service.CreatePlan(t.Zip, files);
        Check(plan.CustomFiles.Single().Path == t.At("dst", extra), "Missing manual destination");
        dst.ApproveCustomFiles(files);
        Reject(() => service.Execute(plan));
        Check(!File.Exists(t.At("dst", extra)), "Legacy approval leaked into a different operation");
        service.Execute(plan, approveCustomFiles: true);
        Check(t.Read(extra) == "manual", "Explicit approval failed");
        Reject(() => service.Execute(service.CreatePlan(t.Zip, files)));
    }

    public static void InvalidSelection(TestFolder t)
    {
        var dst = t.PreparePair();
        var service = new ImportService(dst, t.Backups);
        var file = Archive.Read(t.Zip, dst).First();
        Reject(() => service.CreatePlan(t.Zip, []));
        Reject(() => service.CreatePlan(t.Zip, [file, file]));
        Reject(() => service.CreatePlan(t.Zip, [file with { Path = t.At("dst", "wrong.ini") }]));
        Reject(() => service.CreatePlan(t.Zip, dst.Scan()));
        t.CheckOriginals();
    }

    public static void ChangedDestination(TestFolder t)
    {
        t.Write("src", TestFolder.Settings, "source");
        t.Export();
        var dst = t.Pc("dst");
        var service = new ImportService(dst, t.Backups);
        var plan = service.CreatePlan(t.Zip, Archive.Read(t.Zip, dst));
        Check(plan.ReplacementCount == 0, "Incorrect replacement count");
        t.Write("dst", TestFolder.Settings, "created during confirmation");
        Reject(() => service.Execute(plan));
        Check(t.Read(TestFolder.Settings) == "created during confirmation", "Unconfirmed overwrite");
    }
}
