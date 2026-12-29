using System.IO;

namespace CfgBox;

internal interface IDiscoveryFiles
{
    string? LibraryDirectory(string[] libraries, string relative);
    IEnumerable<string> Children(string folder, bool directories);
    bool PlainPath(string path);
    bool DirectoryExists(string path);
    long? Length(string path);
}

internal sealed class DiscoveryFiles : IDiscoveryFiles
{
    public string? LibraryDirectory(string[] libraries, string relative) =>
        SteamLocator.FindLibraryPath(libraries, relative, Directory.Exists);

    public IEnumerable<string> Children(string folder, bool directories) =>
        DiscoveryPaths.Children(folder, directories);

    public bool PlainPath(string path) => DiscoveryPaths.PlainPath(path);
    public bool DirectoryExists(string path) => Directory.Exists(path);

    public long? Length(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? file.Length : null;
    }
}
