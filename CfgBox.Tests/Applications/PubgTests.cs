using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Applications;

internal static class PubgTests
{
    public static void Scan(TestFolder t)
    {
        const string folder = "Local/TslGame/Saved/Config/WindowsNoEditor/";
        string[] names = ["GameUserSettings.ini", "Engine.ini", "Input.ini", "Scalability.ini"];
        foreach (var name in names) t.Write("src", folder + name, name);
        t.Write("src", folder + "Private.ini", "excluded");
        t.Write("src", folder + "Engine.ini.bak", "excluded");
        t.Write("src", folder + "nested/Input.ini", "excluded");

        var files = t.Pc("src").Scan();
        Check(files.Count == names.Length, "Unexpected PUBG file count");
        foreach (var name in names)
        {
            var file = files.Single(f => f.App == "PUBG" && f.Key == name);
            Check(file.Path == t.At("src", folder + name), $"Wrong PUBG path for {name}");
        }

        t.Export();
        var dst = t.Pc("dst");
        var selected = Archive.Read(t.Zip, dst).Single(f => f.Key == "Input.ini");
        Archive.Import(t.Zip, [selected], dst, t.Backups);
        Check(t.Read(folder + "Input.ini") == "Input.ini", "PUBG input settings missing");
        Check(dst.Scan().Single().Key == "Input.ini", "Unselected PUBG files imported");
    }
}
