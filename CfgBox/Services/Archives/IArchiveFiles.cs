using System.IO;

namespace CfgBox;

internal interface IArchiveFiles
{
    Stream OpenRead(string path);
    Stream CreateNew(string path);
    void FlushToDisk(Stream output);
    void CreateDirectory(string path);
    bool Exists(string path);
    bool PlainPath(string path);
    void Delete(string path);
    void Move(string source, string destination, bool overwrite = false);
    void Replace(string source, string destination, string original);
}

internal sealed class DiskArchiveFiles : IArchiveFiles
{
    internal static DiskArchiveFiles Instance { get; } = new();

    public Stream OpenRead(string path) => File.OpenRead(path);
    public Stream CreateNew(string path) => new FileStream(path, FileMode.CreateNew, FileAccess.Write);
    public void FlushToDisk(Stream output)
    {
        if (output is FileStream file) file.Flush(flushToDisk: true);
        else output.Flush();
    }

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);
    public bool Exists(string path) => File.Exists(path);
    public bool PlainPath(string path) => DiscoveryPaths.PlainPath(path);
    public void Delete(string path) => File.Delete(path);
    public void Move(string source, string destination, bool overwrite = false) => File.Move(source, destination, overwrite);
    public void Replace(string source, string destination, string original) => File.Replace(source, destination, original);
}
