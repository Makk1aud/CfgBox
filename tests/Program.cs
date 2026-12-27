using System.IO.Compression;
using CfgBox;

var cases = new (string Name, Action<TestFolder> Run)[]
{
    ("Scan allowed configs only", Scan),
    ("Accumulate import labels without counting a file twice", ImportLabels),
    ("Show activity labels only for running apps", ActivityLabels),
    ("Allow OBS writes after a warning", RunningObs),
    ("Warn only for selected running apps", RunningWarnings),
    ("Allow mixed import after a warning", RunningMixed),
    ("Delete and restore one OBS scene with its hidden backup", ObsScene),
    ("Include only paired OBS backups when deleting all settings", ObsAll),
    ("Roll back OBS scene deletion when its backup is locked", ObsLocked),
    ("List multiple apps despite a damaged backup", ListBackups),
    ("Remove only the selected backup", DeleteBackup),
    ("Refuse deletion outside the backup directory", OutsideBackup),
    ("Refuse deletion after a backup changes size", ChangedBackup),
    ("Delete one app and restore its settings", DeleteApp),
    ("Delete and restore just one config", DeleteOne),
    ("Refuse single deletion without a backup", DeleteOneNoBackup),
    ("Refuse a substituted path for single deletion", DeleteOneWrongPath),
    ("Refuse deletion without backup or full confirmation", DeleteFailure),
    ("Roll back deletion when second file is locked", DeleteLocked),
    ("Match the Steam account", Steam),
    ("Import selection and restore backup", Restore),
    ("Create missing files without a backup", Create),
    ("Back up only existing files in a mixed import", Mixed),
    ("Refuse a broken backup destination", BackupFailure),
    ("Preserve originals when a target is locked", Locked),
    ("Verify archive again after preview", Corrupted),
    ("Reject a different valid archive after preview", Swapped),
    ("Reject traversal in a manifest", Traversal)
};

int failures = 0;
foreach (var test in cases)
{
    try
    {
        using var folder = new TestFolder();
        test.Run(folder);
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"FAIL {test.Name}: {e}");
        failures++;
    }
}
return failures;

static void Check(bool success, string message)
{
    if (!success) throw new Exception(message);
}

static void Reject(Action run)
{
    try { run(); }
    catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { return; }
    throw new Exception("Operation unexpectedly succeeded");
}

static string SaveBackup(string directory, Catalog catalog)
{
    Directory.CreateDirectory(directory);
    var path = Path.Combine(directory, $"CfgBox_2026-01-02_03-04-05_006_{Guid.NewGuid():N}.zip");
    Archive.Export(path, catalog.Scan());
    return path;
}

static void ListBackups(TestFolder t)
{
    var dst = t.PreparePair();
    t.Write("dst", "Roaming/obs-studio/global.ini", "OBS");
    var valid = SaveBackup(t.Backups, dst);
    var damaged = SaveBackup(t.Backups, dst);
    File.WriteAllText(damaged, "broken");
    var history = BackupHistory.List(t.Backups, dst);
    Check(history.Count == 2, "Backup missing from history");
    var good = history.Single(b => b.Path == valid);
    Check(good.Error is null && good.Size == new FileInfo(valid).Length &&
        good.ModifiedUtc == File.GetLastWriteTimeUtc(valid), "Incorrect backup metadata");
    Check(good.Files.Count == 3 && good.Files.Count(f => f.App == "Visual Studio Code") == 2 &&
        good.Files.Single(f => f.App == "OBS Studio").Key == "global.ini", "Wrong backup contents");
    var bad = history.Single(b => b.Path == damaged);
    Check(!string.IsNullOrWhiteSpace(bad.Error) && bad.Files.Count == 0, "Corruption not reported");
}

static void DeleteBackup(TestFolder t)
{
    var dst = t.PreparePair();
    var selected = SaveBackup(t.Backups, dst);
    var other = SaveBackup(t.Backups, dst);
    var original = File.ReadAllBytes(other);
    BackupHistory.Delete(t.Backups, BackupHistory.List(t.Backups, dst).Single(b => b.Path == selected));
    Check(!File.Exists(selected) && BackupHistory.List(t.Backups, dst).Single().Path == other,
        "Wrong backup deleted");
    Check(original.SequenceEqual(File.ReadAllBytes(other)), "Other backup changed");
    t.CheckOriginals();
}

static void OutsideBackup(TestFolder t)
{
    var dst = t.PreparePair();
    var inside = SaveBackup(t.Backups, dst);
    var sibling = t.Backups + "-other";
    var outside = SaveBackup(sibling, dst);
    var entry = BackupHistory.List(sibling, dst).Single();
    Reject(() => BackupHistory.Delete(t.Backups, entry));
    Check(File.Exists(inside) && File.Exists(outside), "Deletion crossed the directory boundary");
    t.CheckOriginals();
}

static void ChangedBackup(TestFolder t)
{
    var dst = t.PreparePair();
    var path = SaveBackup(t.Backups, dst);
    var backup = BackupHistory.List(t.Backups, dst).Single();
    File.AppendAllText(path, "changed");
    File.SetLastWriteTimeUtc(path, backup.ModifiedUtc);
    Reject(() => BackupHistory.Delete(t.Backups, backup));
    Check(File.Exists(path), "Changed backup deleted");
    t.CheckOriginals();
}

static void ObsScene(TestFolder t)
{
    const string other = "Roaming/obs-studio/basic/scenes/Other.json";
    var dst = t.PrepareObs();
    t.Write("dst", other, "second scene");
    t.Write("dst", other + ".bak", "previous second scene");
    var scan = dst.Scan();
    Check(scan.Count == 2 && scan.Any(f => f.Path == t.At("dst", other)), "Unexpected OBS scan");
    var scene = scan.Single(f => f.Path == t.At("dst", TestFolder.Scene));
    var zip = Archive.DeleteConfig(scene, dst, t.Backups);
    Check(!File.Exists(scene.Path) && !File.Exists(scene.Path + ".bak"), "Scene or backup remains");
    Check(t.Read(other) == "second scene" && t.Read(other + ".bak") == "previous second scene" &&
        t.Read(TestFolder.ServiceBak) == "secret", "Unrelated OBS files changed");
    var files = Archive.Read(zip, dst);
    Check(files.Count == 2 && files.Any(f => f.Path == scene.Path) &&
        files.Any(f => f.Path == scene.Path + ".bak"), "Scene pair missing from ZIP");
    Archive.Import(zip, files, dst, t.Backups);
    Check(t.Read(TestFolder.Scene) == "scene" && t.Read(TestFolder.Scene + ".bak") == "previous scene",
        "Scene pair was not restored");
}

static void ObsAll(TestFolder t)
{
    const string encoder = "Roaming/obs-studio/basic/profiles/Main/streamEncoder.json";
    const string orphan = "Roaming/obs-studio/basic/scenes/Orphan.json.bak";
    const string orphanEncoder = "Roaming/obs-studio/basic/profiles/Other/streamEncoder.json.bak";
    var dst = t.PrepareObs();
    t.Write("dst", encoder, "encoder");
    t.Write("dst", encoder + ".bak", "previous encoder");
    t.Write("dst", orphan, "orphan scene");
    t.Write("dst", orphanEncoder, "orphan encoder");
    var scan = dst.Scan();
    Check(scan.Count == 2 && scan.All(f => !f.Path.EndsWith(".bak")), "OBS backups visible in scan");
    var zip = Archive.DeleteSettings("OBS Studio", scan, dst, t.Backups);
    string[] expected = [TestFolder.Scene, TestFolder.Scene + ".bak", encoder, encoder + ".bak"];
    Check(expected.All(name => !File.Exists(t.At("dst", name))), "OBS settings or paired backups remain");
    Check(t.Read(orphan) == "orphan scene" && t.Read(orphanEncoder) == "orphan encoder" &&
        t.Read(TestFolder.ServiceBak) == "secret", "Removed unrelated OBS backup");
    var files = Archive.Read(zip, dst);
    Check(files.Count == expected.Length && expected.All(name => files.Any(f => f.Path == t.At("dst", name))),
        "Unexpected OBS backup contents");
    Archive.Import(zip, files, dst, t.Backups);
    Check(t.Read(encoder) == "encoder" && t.Read(encoder + ".bak") == "previous encoder",
        "Encoder pair was not restored");
}

static void ObsLocked(TestFolder t)
{
    var dst = t.PrepareObs();
    var scene = dst.Scan().Single();
    using (File.OpenRead(t.At("dst", TestFolder.Scene + ".bak")))
        Reject(() => Archive.DeleteConfig(scene, dst, t.Backups));
    Check(t.Read(TestFolder.Scene) == "scene" && t.Read(TestFolder.Scene + ".bak") == "previous scene",
        "Locked OBS backup caused a partial deletion");
}

static void DeleteApp(TestFolder t)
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

static void DeleteOne(TestFolder t)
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

static void DeleteOneNoBackup(TestFolder t)
{
    var dst = t.PreparePair();
    var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
    File.WriteAllText(t.Backups, "blocked");
    Reject(() => Archive.DeleteConfig(file, dst, t.Backups));
    t.CheckOriginals();
}

static void DeleteOneWrongPath(TestFolder t)
{
    var dst = t.PreparePair();
    var file = dst.Scan().Single(f => f.Path == t.At("dst", TestFolder.Settings));
    var forged = file with { Path = t.At("dst", TestFolder.Bindings) };
    Reject(() => Archive.DeleteConfig(forged, dst, t.Backups));
    t.CheckOriginals();
}

static void DeleteFailure(TestFolder t)
{
    var dst = t.PreparePair();
    var files = dst.Scan();
    Reject(() => Archive.DeleteSettings(files[0].App, [files[0]], dst, t.Backups));
    File.WriteAllText(t.Backups, "blocked");
    Reject(() => Archive.DeleteSettings(files[0].App, files, dst, t.Backups));
    t.CheckOriginals();
}

static void DeleteLocked(TestFolder t)
{
    var dst = t.PreparePair();
    var files = dst.Scan();
    using (File.OpenRead(files[1].Path))
        Reject(() => Archive.DeleteSettings(files[0].App, files, dst, t.Backups));
    t.CheckOriginals();
    Check(Archive.Read(Directory.GetFiles(t.Backups).Single(), dst).Count == 2, "Missing backup");
}

static void RunningObs(TestFolder t)
{
    const string scene = "Roaming/obs-studio/basic/scenes/Main.json";
    t.Write("src", scene, "new");
    t.Export();
    t.Write("dst", scene, "old");
    var dst = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), _ => true);
    var files = dst.Scan();
    Check(dst.RunningWarning(files).Contains("OBS Studio"), "Missing OBS warning");
    var single = Archive.DeleteConfig(files.Single(), dst, t.Backups);
    Check(!File.Exists(t.At("dst", scene)) && File.Exists(single), "Single deletion failed");
    Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
    Check(t.Read(scene) == "new", "Import failed while OBS was running");
    var all = Archive.DeleteSettings("OBS Studio", dst.Scan(), dst, t.Backups);
    Check(!File.Exists(t.At("dst", scene)) && File.Exists(all), "App deletion failed");
    Archive.Import(single, Archive.Read(single, dst), dst, t.Backups);
    Check(t.Read(scene) == "old", "Original OBS settings were not restored");
}

static Dictionary<string, string> PrepareApps(TestFolder t)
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

static void ImportLabels(TestFolder t)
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

static void ActivityLabels(TestFolder t)
{
    var apps = PrepareApps(t).Keys;
    foreach (var active in apps)
    {
        var catalog = new Catalog(t.At("dst", "Roaming"), t.At("dst", "Steam"), name => name == active);
        foreach (var app in apps)
            Check(catalog.ActivityLabel(app) == (app == active ? "Запущено" : ""), $"Wrong activity for {app}");
    }
}

static void RunningWarnings(TestFolder t)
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

static void RunningMixed(TestFolder t)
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

static void Scan(TestFolder t)
{
    string[] allowed = [
        TestFolder.Settings, TestFolder.Bindings, "Roaming/.minecraft/options.txt",
        "Roaming/obs-studio/basic/scenes/Сцена 1.json",
        "Roaming/obs-studio/basic/profiles/Мой профиль/basic.ini",
        "Roaming/obs-studio/global.ini", TestFolder.SteamKeys,
        "Steam/steamapps/common/Counter-Strike Global Offensive/game/csgo/cfg/autoexec.cfg"
    ];
    foreach (var name in allowed) t.Write("src", name, "config");
    t.Write("src", "Roaming/obs-studio/basic/profiles/Мой профиль/service.json", "secret");
    t.Write("src", "Roaming/Code/User/globalStorage/state.vscdb", "storage");
    t.Write("src", "Roaming/.minecraft/launcher_accounts.json", "secret");
    t.Write("src", "Steam/config/loginusers.vdf", "secret");
    var src = t.Pc("src");
    var files = src.Scan();
    Check(files.Count == allowed.Length, $"Unexpected scan: {string.Join(", ", files.Select(f => f.Path))}");
    foreach (var name in allowed)
        Check(files.Any(f => f.Path == t.At("src", name)), $"Missing {name}");
    foreach (var file in files)
        Check(src.Resolve(file.App, file.Key)?.Path == file.Path, $"Cannot resolve {file.Key}");
    Check(src.Resolve("OBS Studio", "basic/scenes/../service.json") is null, "Accepted traversal");
    Check(src.Resolve("Visual Studio Code", "settings.json:stream") is null, "Accepted ADS");
}

static void Steam(TestFolder t)
{
    t.Write("src", TestFolder.SteamKeys, "binds");
    t.Export();
    Directory.CreateDirectory(t.At("dst", "Steam/userdata/456"));
    var unavailable = Archive.Read(t.Zip, t.Pc("dst")).Single();
    Check(string.IsNullOrEmpty(unavailable.Path), "Redirected to another account");
    Directory.CreateDirectory(t.At("dst", "Steam/userdata/123"));
    var mapped = Archive.Read(t.Zip, t.Pc("dst")).Single();
    Check(mapped.Path == t.At("dst", TestFolder.SteamKeys), "Wrong destination");
}

static void Restore(TestFolder t)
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

static void Create(TestFolder t)
{
    t.Write("src", TestFolder.Settings, "тема");
    t.Export();
    var dst = t.Pc("dst");
    var backup = Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
    Check(backup is null && t.Read(TestFolder.Settings) == "тема", "Incorrect first import");
}

static void BackupFailure(TestFolder t)
{
    var dst = t.PreparePair();
    var files = Archive.Read(t.Zip, dst);
    File.WriteAllText(t.Backups, "occupied");
    Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
    t.CheckOriginals();
}

static void Mixed(TestFolder t)
{
    var dst = t.PreparePair();
    File.Delete(t.At("dst", TestFolder.Bindings));
    var backup = Archive.Import(t.Zip, Archive.Read(t.Zip, dst), dst, t.Backups);
    Check(t.Read(TestFolder.Settings) == "new settings" && t.Read(TestFolder.Bindings) == "new bindings",
        "Mixed import did not write all selected files");
    Check(backup != null && Archive.Read(backup, dst).Single().Path == t.At("dst", TestFolder.Settings),
        "Backup must contain only the original file");
}

static void Locked(TestFolder t)
{
    var dst = t.PreparePair();
    var files = Archive.Read(t.Zip, dst);
    using (File.Open(files.Last().Path, FileMode.Open, FileAccess.Read, FileShare.Read))
        Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
    t.CheckOriginals();
}

static void Corrupted(TestFolder t)
{
    var dst = t.PreparePair();
    var files = Archive.Read(t.Zip, dst);
    using (var zip = ZipFile.Open(t.Zip, ZipArchiveMode.Update))
    using (var stream = zip.GetEntry("data/00001.bin")!.Open())
        stream.WriteByte(0xff);
    Reject(() => Archive.Read(t.Zip, dst));
    Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
    t.CheckOriginals();
}

static void Traversal(TestFolder t)
{
    var dst = t.PreparePair();
    using (var zip = ZipFile.Open(t.Zip, ZipArchiveMode.Update))
    {
        var entry = zip.GetEntry("manifest.json")!;
        string original;
        using (var reader = new StreamReader(entry.Open())) original = reader.ReadToEnd();
        entry.Delete();
        using var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open());
        writer.Write(original.Replace("settings.json", "../settings.json"));
    }
    Reject(() => Archive.Read(t.Zip, dst));
    t.CheckOriginals();
}

static void Swapped(TestFolder t)
{
    var dst = t.PreparePair();
    var files = Archive.Read(t.Zip, dst);
    t.Write("src", TestFolder.Settings, "bad settings");
    File.Delete(t.Zip);
    t.Export();
    Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
    t.CheckOriginals();
}

sealed class TestFolder : IDisposable
{
    public const string Scene = "Roaming/obs-studio/basic/scenes/Сцена.json";
    public const string ServiceBak = "Roaming/obs-studio/basic/profiles/Main/service.json.bak";
    public const string Settings = "Roaming/Code/User/settings.json";
    public const string Bindings = "Roaming/Code/User/keybindings.json";
    public const string SteamKeys = "Steam/userdata/123/730/local/cfg/cs2_user_keys_0_slot0.vcfg";
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("CfgBox-tests-");
    public string Zip => Path.Combine(root.FullName, "transfer.zip");
    public string Backups => Path.Combine(root.FullName, "backups");
    public string At(string pc, string name) => Path.GetFullPath(Path.Combine(root.FullName, pc, name));
    public Catalog Pc(string pc) => new(At(pc, "Roaming"), At(pc, "Steam"), _ => false);
    public void Export() => Archive.Export(Zip, Pc("src").Scan());
    public string Read(string name) => File.ReadAllText(At("dst", name));
    public void Write(string pc, string name, string content)
    {
        var path = At(pc, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
    public Catalog PrepareObs()
    {
        Write("dst", Scene, "scene");
        Write("dst", Scene + ".bak", "previous scene");
        Write("dst", ServiceBak, "secret");
        return Pc("dst");
    }
    public Catalog PreparePair()
    {
        Write("src", Settings, "new settings");
        Write("src", Bindings, "new bindings");
        Write("dst", Settings, "old settings");
        Write("dst", Bindings, "old bindings");
        Export();
        return Pc("dst");
    }
    public void CheckOriginals()
    {
        if (Read(Settings) != "old settings" || Read(Bindings) != "old bindings")
            throw new Exception("Originals have changed");
    }
    public void Dispose() => root.Delete(recursive: true);
}
