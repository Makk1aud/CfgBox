using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class ObsTests
{
    [Fact]
    public void RunningObs()
    {
        using var t = new TestFolder();
        const string scene = "Roaming/obs-studio/basic/scenes/Main.json";
        t.Write("src", scene, "new");
        t.Export();
        t.Write("dst", scene, "old");
        var dst = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), _ => true);
        var files = dst.Scan();
        Assert.True(dst.RunningWarning(files).Contains("OBS Studio"), "Missing OBS warning");
        var single = Archive.DeleteConfig(files.Single(), dst, t.Backups);
        Assert.True(!File.Exists(t.At("dst", scene)) && File.Exists(single), "Single deletion failed");
        Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
        Assert.True(t.Read(scene) == "new", "Import failed while OBS was running");
        var all = Archive.DeleteSettings("OBS Studio", dst.Scan(), dst, t.Backups);
        Assert.True(!File.Exists(t.At("dst", scene)) && File.Exists(all), "App deletion failed");
        Archive.Import(single, Archive.Read(single, dst), dst, t.Backups);
        Assert.True(t.Read(scene) == "old", "Original OBS settings were not restored");
    }

    [Fact]
    public void ObsScene()
    {
        using var t = new TestFolder();
        const string other = "Roaming/obs-studio/basic/scenes/Other.json";
        var dst = t.PrepareObs();
        t.Write("dst", other, "second scene");
        t.Write("dst", other + ".bak", "previous second scene");
        var scan = dst.Scan();
        Assert.True(scan.Count == 2 && scan.Any(f => f.Path == t.At("dst", other)), "Unexpected OBS scan");
        var scene = scan.Single(f => f.Path == t.At("dst", TestFolder.Scene));
        var zip = Archive.DeleteConfig(scene, dst, t.Backups);
        Assert.True(!File.Exists(scene.Path) && !File.Exists(scene.Path + ".bak"), "Scene or backup remains");
        Assert.True(t.Read(other) == "second scene" && t.Read(other + ".bak") == "previous second scene" &&
            t.Read(TestFolder.ServiceBak) == "secret", "Unrelated OBS files changed");
        var files = Archive.Read(zip, dst);
        Assert.True(files.Count == 2 && files.Any(f => f.Path == scene.Path) &&
            files.Any(f => f.Path == scene.Path + ".bak"), "Scene pair missing from ZIP");
        Archive.Import(zip, files, dst, t.Backups);
        Assert.True(t.Read(TestFolder.Scene) == "scene" && t.Read(TestFolder.Scene + ".bak") == "previous scene",
            "Scene pair was not restored");
    }

    [Fact]
    public void ObsAll()
    {
        using var t = new TestFolder();
        const string encoder = "Roaming/obs-studio/basic/profiles/Main/streamEncoder.json";
        const string orphan = "Roaming/obs-studio/basic/scenes/Orphan.json.bak";
        const string orphanEncoder = "Roaming/obs-studio/basic/profiles/Other/streamEncoder.json.bak";
        var dst = t.PrepareObs();
        t.Write("dst", encoder, "encoder");
        t.Write("dst", encoder + ".bak", "previous encoder");
        t.Write("dst", orphan, "orphan scene");
        t.Write("dst", orphanEncoder, "orphan encoder");
        var scan = dst.Scan();
        Assert.True(scan.Count == 2 && scan.All(f => !f.Path.EndsWith(".bak")), "OBS backups visible in scan");
        var zip = Archive.DeleteSettings("OBS Studio", scan, dst, t.Backups);
        string[] expected = [TestFolder.Scene, TestFolder.Scene + ".bak", encoder, encoder + ".bak"];
        Assert.True(expected.All(name => !File.Exists(t.At("dst", name))), "OBS settings or paired backups remain");
        Assert.True(t.Read(orphan) == "orphan scene" && t.Read(orphanEncoder) == "orphan encoder" &&
            t.Read(TestFolder.ServiceBak) == "secret", "Removed unrelated OBS backup");
        var files = Archive.Read(zip, dst);
        Assert.True(files.Count == expected.Length && expected.All(name => files.Any(f => f.Path == t.At("dst", name))),
            "Unexpected OBS backup contents");
        Archive.Import(zip, files, dst, t.Backups);
        Assert.True(t.Read(encoder) == "encoder" && t.Read(encoder + ".bak") == "previous encoder",
            "Encoder pair was not restored");
    }

    [Fact]
    public void ObsLocked()
    {
        using var t = new TestFolder();
        var dst = t.PrepareObs();
        var scene = dst.Scan().Single();
        using (File.OpenRead(t.At("dst", TestFolder.Scene + ".bak")))
            Reject(() => Archive.DeleteConfig(scene, dst, t.Backups));
        Assert.True(t.Read(TestFolder.Scene) == "scene" && t.Read(TestFolder.Scene + ".bak") == "previous scene",
            "Locked OBS backup caused a partial deletion");
    }
}
