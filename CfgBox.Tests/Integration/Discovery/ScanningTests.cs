using CfgBox.Tests.Infrastructure;

namespace CfgBox.Tests.Integration.Discovery;

[Trait("Category", "Integration")]
public sealed class ScanningTests
{
    [Fact]
    public void Scan()
    {
        using var t = new TestFolder();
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
        Assert.True(files.Count == allowed.Length, $"Unexpected scan: {string.Join(", ", files.Select(f => f.Path))}");
        foreach (var name in allowed)
            Assert.True(files.Any(f => f.Path == t.At("src", name)), $"Missing {name}");
        foreach (var file in files)
            Assert.True(src.Resolve(file.App, file.Key)?.Path == file.Path, $"Cannot resolve {file.Key}");
        Assert.True(src.Resolve("OBS Studio", "basic/scenes/../service.json") is null, "Accepted traversal");
        Assert.True(src.Resolve("Visual Studio Code", "settings.json:stream") is null, "Accepted ADS");
    }

    [Fact]
    public void Steam()
    {
        using var t = new TestFolder();
        t.Write("src", TestFolder.SteamKeys, "binds");
        t.Export();
        Directory.CreateDirectory(t.At("dst", "Steam/userdata/456"));
        var unavailable = Archive.Read(t.Zip, t.Pc("dst")).Single();
        Assert.True(string.IsNullOrEmpty(unavailable.Path), "Redirected to another account");
        Directory.CreateDirectory(t.At("dst", "Steam/userdata/123"));
        var mapped = Archive.Read(t.Zip, t.Pc("dst")).Single();
        Assert.True(mapped.Path == t.At("dst", TestFolder.SteamKeys), "Wrong destination");
    }
}
