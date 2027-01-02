using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class StatusTests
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

    [Fact]
    public void ActivityLabels()
    {
        using var t = new TestFolder();
        var apps = PrepareApps(t).Keys;
        foreach (var active in apps)
        {
            var catalog = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), name => name == active);
            foreach (var app in apps)
                Assert.True(catalog.ActivityLabel(app) == (app == active ? "Запущено" : ""), $"Wrong activity for {app}");
        }
    }

    [Fact]
    public void ImportLabels()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        t.Write("src", TestFolder.Scene, "scene");
        t.Export();
        var files = Archive.Read(t.Zip, dst);
        var code = files.Where(f => f.App == "Visual Studio Code").ToList();
        var obs = files.Where(f => f.App == "OBS Studio").ToList();
        Assert.True(code.Count == 2 && obs.Count == 1, "Unexpected import groups");
        var status = new ImportStatus();
        Assert.True(status.Label(code) == "" && status.Label(obs) == "", "Status shown before import");
        status.Record([code[0]]);
        Assert.True(status.Label(code) == "Импортировано 1 из 2" && status.Label(obs) == "", "Incorrect partial status");
        status.Record([code[0]]);
        Assert.True(status.Label(code) == "Импортировано 1 из 2", "Repeated import counted twice");
        status.Record(obs);
        Assert.True(status.Label(obs) == "Импортировано" && status.Label(code) == "Импортировано 1 из 2",
            "Another app lost its partial status");
        status.Record([code[1]]);
        Assert.True(status.Label(code) == "Импортировано" && status.Label(obs) == "Импортировано", "Missing full status");
        status.Clear();
        Assert.True(status.Label(code) == "" && status.Label(obs) == "", "Status retained after clear");
    }

    [Fact]
    public void RunningWarnings()
    {
        using var t = new TestFolder();
        var paths = PrepareApps(t);
        var files = t.Pc("dst").Scan();
        Assert.True(t.Pc("dst").RunningWarning(files) == "", "Warning when all apps are closed");
        foreach (var app in paths.Keys)
        {
            var dst = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), name => name == app);
            var warning = dst.RunningWarning(files);
            Assert.True(paths.Keys.All(name => warning.Contains(name) == (name == app)), $"Incorrect warning for {app}");
            Assert.True(dst.RunningWarning(files.Where(f => f.App != app)) == "", $"Warned for unselected {app}");
            Assert.True(dst.RunningWarning([]) == "", "Warning with empty selection");
        }
    }

    [Fact]
    public void RunningMixed()
    {
        using var t = new TestFolder();
        var paths = PrepareApps(t);
        var dst = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"),
            name => name is "Visual Studio Code" or "Minecraft" or "OBS Studio");
        var files = Archive.Read(t.Zip, dst);
        Assert.True(files.Count == paths.Count && files.All(f => f.Path == t.At("dst", paths[f.App])), "Missing target");
        var selected = files.Where(f => f.App != "Minecraft").ToList();
        var warning = dst.RunningWarning(selected);
        Assert.True(warning.Contains("Visual Studio Code") && warning.Contains("OBS Studio") &&
            !warning.Contains("Minecraft") && !warning.Contains("Counter-Strike 2"), "Incorrect mixed warning");
        var backup = Archive.Import(t.Zip, selected, dst, t.Backups);
        var saved = Archive.Read(backup!, dst);
        Assert.True(saved.Count == selected.Count && saved.All(f => f.App != "Minecraft"), "Unexpected backup selection");
        foreach (var (app, path) in paths)
            Assert.True(t.Read(path) == (app == "Minecraft" ? "old " : "new ") + app, $"Wrong content for {app}");
    }
}
