using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Applications;

internal static class ScanningTests
{
    public static void Scan(TestFolder t)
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

    public static void Steam(TestFolder t)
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
}
