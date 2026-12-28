namespace CfgBox.Tests.Infrastructure;

internal sealed class TestFolder : IDisposable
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
