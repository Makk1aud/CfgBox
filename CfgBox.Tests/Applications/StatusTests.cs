using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Applications;

internal static class StatusTests
{
    private static Dictionary<string, string> PrepareApps(TestFolder t)
    {
        var paths = new Dictionary<string, string>
        {
            ["Counter-Strike 2"] = TestFolder.SteamKeys,
            ["OBS Studio"] = TestFolder.Scene,
            ["Visual Studio Code"] = TestFolder.Settings,
            ["Minecraft"] = "Roaming/.minecraft/options.txt"
        };
        foreach (var (app, path) in paths)
        {
            t.Write("src", path, "new " + app);
            t.Write("dst", path, "old " + app);
        }
        t.Export();
        return paths;
    }

    public static void ActivityLabels(TestFolder t)
    {
        var apps = PrepareApps(t).Keys;
        foreach (var active in apps)
        {
            var catalog = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), name => name == active);
            foreach (var app in apps)
                Check(catalog.ActivityLabel(app) == (app == active ? "Запущено" : ""), $"Wrong activity for {app}");
        }
    }

    public static void ImportLabels(TestFolder t)
    {
        var dst = t.PreparePair();
        t.Write("src", TestFolder.Scene, "scene");
        t.Export();
        var files = Archive.Read(t.Zip, dst);
        var code = files.Where(f => f.App == "Visual Studio Code").ToList();
        var obs = files.Where(f => f.App == "OBS Studio").ToList();
        Check(code.Count == 2 && obs.Count == 1, "Unexpected import groups");
        var status = new ImportStatus();
        Check(status.Label(code) == "" && status.Label(obs) == "", "Status shown before import");
        status.Record([code[0]]);
        Check(status.Label(code) == "Импортировано 1 из 2" && status.Label(obs) == "", "Incorrect partial status");
        status.Record([code[0]]);
        Check(status.Label(code) == "Импортировано 1 из 2", "Repeated import counted twice");
        status.Record(obs);
        Check(status.Label(obs) == "Импортировано" && status.Label(code) == "Импортировано 1 из 2",
            "Another app lost its partial status");
        status.Record([code[1]]);
        Check(status.Label(code) == "Импортировано" && status.Label(obs) == "Импортировано", "Missing full status");
        status.Clear();
        Check(status.Label(code) == "" && status.Label(obs) == "", "Status retained after clear");
    }

    public static void RunningWarnings(TestFolder t)
    {
        var paths = PrepareApps(t);
        var files = t.Pc("dst").Scan();
        Check(t.Pc("dst").RunningWarning(files) == "", "Warning when all apps are closed");
        foreach (var app in paths.Keys)
        {
            var dst = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), name => name == app);
            var warning = dst.RunningWarning(files);
            Check(paths.Keys.All(name => warning.Contains(name) == (name == app)), $"Incorrect warning for {app}");
            Check(dst.RunningWarning(files.Where(f => f.App != app)) == "", $"Warned for unselected {app}");
            Check(dst.RunningWarning([]) == "", "Warning with empty selection");
        }
    }

    public static void RunningMixed(TestFolder t)
    {
        var paths = PrepareApps(t);
        var dst = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"),
            name => name is "Visual Studio Code" or "Minecraft" or "OBS Studio");
        var files = Archive.Read(t.Zip, dst);
        Check(files.Count == paths.Count && files.All(f => f.Path == t.At("dst", paths[f.App])), "Missing target");
        var selected = files.Where(f => f.App != "Minecraft").ToList();
        var warning = dst.RunningWarning(selected);
        Check(warning.Contains("Visual Studio Code") && warning.Contains("OBS Studio") &&
            !warning.Contains("Minecraft") && !warning.Contains("Counter-Strike 2"), "Incorrect mixed warning");
        var backup = Archive.Import(t.Zip, selected, dst, t.Backups);
        var saved = Archive.Read(backup!, dst);
        Check(saved.Count == selected.Count && saved.All(f => f.App != "Minecraft"), "Unexpected backup selection");
        foreach (var (app, path) in paths)
            Check(t.Read(path) == (app == "Minecraft" ? "old " : "new ") + app, $"Wrong content for {app}");
    }
}
