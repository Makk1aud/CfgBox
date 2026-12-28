using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Archives;

[Trait("Category", "Integration")]
public sealed class ModTests
{
    const string Definition = """
        {
          "name": "Deadlock",
          "processes": [],
          "locations": [{
            "root": "Roaming",
            "directory": "TestMods",
            "files": [{ "key": "pak01_dir.vpk", "label": "Мод" }]
          }]
        }
        """;

    [Fact]
    public void LargeMod()
    {
        using var t = new TestFolder();
        const string relative = "Roaming/TestMods/pak01_dir.vpk";
        const long size = 64L * 1024 * 1024 + 1;
        t.Write("src", "definitions/deadlock.json", Definition);
        Catalog Load(string pc) => new(t.At(pc, "Roaming"), t.At(pc, "Steam"), _ => false,
            t.At("src", "definitions"));

        t.Write("src", relative, "start");
        using (var stream = File.OpenWrite(t.At("src", relative)))
        {
            stream.Position = size - 1;
            stream.WriteByte(42);
        }
        var file = Load("src").Scan().Single();
        Reject(() => Archive.Export(t.Zip, [file with { App = "Other" }]));
        Reject(() => Archive.Export(t.Zip, [file with { Key = "settings.cfg" }]));
        Archive.Export(t.Zip, [file]);

        t.Write("dst", relative, "old");
        var dst = Load("dst");
        var files = Archive.Read(t.Zip, dst);
        Assert.True(files.Single().Size == size, "Incorrect mod size");
        var backup = Archive.Import(t.Zip, files, dst, t.Backups);
        using (var input = File.OpenRead(t.At("dst", relative)))
        {
            Assert.True(input.Length == size && input.ReadByte() == 's', "Invalid mod contents");
            input.Position = size - 1;
            Assert.True(input.ReadByte() == 42, "Mod was truncated");
        }
        var modBackup = Archive.Import(backup!, Archive.Read(backup!, dst), dst, t.Backups);
        Assert.True(t.Read(relative) == "old", "Old mod was not restored");
        Assert.True(Archive.Read(modBackup!, dst).Single().Size == size, "Missing large mod backup");
    }
}
