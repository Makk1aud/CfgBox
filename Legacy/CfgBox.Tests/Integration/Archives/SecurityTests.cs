using System.IO.Compression;
using CfgBox.Tests.Infrastructure;
using static CfgBox.Tests.Infrastructure.Assertions;

namespace CfgBox.Tests.Integration.Archives;

[Trait("Category", "Integration")]
public sealed class SecurityTests
{
    [Fact]
    public void Corrupted()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var files = Archive.Read(t.Zip, dst);
        using (var zip = ZipFile.Open(t.Zip, ZipArchiveMode.Update))
        using (var stream = zip.GetEntry("data/00001.bin")!.Open())
            stream.WriteByte(0xff);
        Reject(() => Archive.Read(t.Zip, dst));
        Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        t.CheckOriginals();
    }

    [Fact]
    public void Swapped()
    {
        using var t = new TestFolder();
        var dst = t.PreparePair();
        var files = Archive.Read(t.Zip, dst);
        t.Write("src", TestFolder.Settings, "bad settings");
        File.Delete(t.Zip);
        t.Export();
        Reject(() => Archive.Import(t.Zip, files, dst, t.Backups));
        t.CheckOriginals();
    }

    [Fact]
    public void Traversal()
    {
        using var t = new TestFolder();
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
}
