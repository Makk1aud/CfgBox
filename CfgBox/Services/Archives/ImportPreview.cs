using System.IO;
using System.IO.Compression;
using static CfgBox.ArchiveFormat;

namespace CfgBox;

internal readonly record struct Destination(bool Exists, long Length, DateTime ModifiedUtc);

internal interface IImportPreview
{
    List<Item> ReadEntries(string path);
    Config? Resolve(string app, string key);
    string RunningWarning(IEnumerable<Config> files);
    Destination Inspect(string path);
}

internal sealed class ImportPreview(Catalog catalog) : IImportPreview
{
    public List<Item> ReadEntries(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        return ReadIndex(archive);
    }

    public Config? Resolve(string app, string key) => catalog.Resolve(app, key);
    public string RunningWarning(IEnumerable<Config> files) => catalog.RunningWarning(files);

    public Destination Inspect(string path)
    {
        var file = new FileInfo(path);
        if (Directory.Exists(path))
            throw new IOException($"Вместо файла найдена папка: {path}");
        return file.Exists ? new(true, file.Length, file.LastWriteTimeUtc) : default;
    }
}
