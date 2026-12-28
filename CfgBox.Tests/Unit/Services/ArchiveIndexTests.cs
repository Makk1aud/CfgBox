using System.IO.Compression;
using System.Text;
using System.Text.Json;
using static CfgBox.ArchiveFormat;

namespace CfgBox.Tests.Unit.Services;

[Trait("Category", "Unit")]
public sealed class ArchiveIndexTests
{
    static readonly Item Settings = new("Editor", "prefs/settings.ini", 1, new string('a', 64));
    static string Header => JsonSerializer.Serialize(new Manifest(1, [Settings]));

    static List<Item> Read(params (string Name, string Data)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data) in entries)
            {
                using var output = zip.CreateEntry(name).Open();
                output.Write(Encoding.UTF8.GetBytes(data));
            }
        }
        buffer.Position = 0;
        using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
        return ReadIndex(archive);
    }

    [Fact]
    public void ReadsEntriesByIndexRegardlessOfPhysicalOrder()
    {
        var empty = Settings with { App = "Second", Size = 0 };
        var manifest = new Manifest(1, [Settings, empty]);
        var files = Read(("data/00001.bin", ""), ("manifest.json", JsonSerializer.Serialize(manifest)),
            ("data/00000.bin", "x"));

        Assert.Equal(manifest.Files, files);
    }

    [Theory]
    [InlineData("missing.json", "{}")]
    [InlineData("manifest.json", "")]
    [InlineData("manifest.json", "null")]
    [InlineData("manifest.json", "{")]
    [InlineData("manifest.json", "{\"Version\":1,\"Files\":[]}")]
    [InlineData("manifest.json", "{\"Version\":1,\"Files\":[null]}")]
    public void RejectsMissingOrInvalidHeader(string name, string data)
    {
        Assert.Throws<InvalidDataException>(() => Read((name, data)));
    }

    [Theory]
    [InlineData("data/00001.bin", "x")]
    [InlineData("data/00000.bin", "")]
    [InlineData("data/00000.bin", "xx")]
    public void RejectsWrongIndexOrLength(string name, string data)
    {
        Assert.Throws<InvalidDataException>(() => Read(("manifest.json", Header), (name, data)));
    }

    [Fact]
    public void RejectsUnlistedPayload()
    {
        Assert.Throws<InvalidDataException>(() =>
            Read(("manifest.json", Header), ("data/00000.bin", "x"), ("unlisted", "x")));
    }

    [Theory]
    [InlineData("..", "safe.ini")]
    [InlineData("Editor", "prefs/../unsafe")]
    [InlineData("Editor", "prefs//empty")]
    [InlineData("Editor", "prefs/bad.")]
    [InlineData("Editor", "prefs/bad ")]
    [InlineData("Editor", "prefs/stream:other")]
    [InlineData("Editor", "prefs\\unsafe")]
    public void RejectsUnsafeNameSegments(string app, string key)
    {
        Reject(Settings with { App = app, Key = key });
    }

    [Fact]
    public void RejectsOversizedSegmentsAndKeys()
    {
        Reject(Settings with { Key = new string('x', 256) });
        Reject(Settings with { Key = string.Join("/", Enumerable.Repeat(new string('x', 210), 5)) });
    }

    [Fact]
    public void RequiresExactly64HexDigits()
    {
        Reject(Settings with { Sha256 = new string('a', 63) });
        Reject(Settings with { Sha256 = new string('f', 65) });
        Reject(Settings with { Sha256 = new string('0', 63) + "G" });
    }

    [Fact]
    public void RejectsCaseInsensitiveDuplicateWithinAnApplication()
    {
        Reject(Settings, Settings with { App = "EDITOR", Key = "Prefs/Settings.ini" });
    }

    [Fact]
    public void EnforcesVersionAndFileCount()
    {
        Assert.Throws<InvalidDataException>(() => CheckManifest(new Manifest(2, [Settings])));
        var files = Enumerable.Range(0, 4096).Select(i => Settings with { Key = $"file{i}" }).ToList();
        Assert.Equal(4096, CheckManifest(new Manifest(1, files)).Count);
        files.Add(Settings);
        Assert.Throws<InvalidDataException>(() => CheckManifest(new Manifest(1, files)));
    }

    static void Reject(params Item[] files) =>
        Assert.Throws<InvalidDataException>(() => CheckManifest(new Manifest(1, files.ToList())));
}
