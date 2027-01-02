using System.IO;
using Microsoft.Win32;

namespace CfgBox;

internal interface IIconPlatform<TImage> where TImage : class
{
    string Folder(Environment.SpecialFolder folder);
    string? SteamFile(string path);
    string? RegistryPath(RegistryHive hive, string key, string? value = null);
    string[] PackageIds(string key);
    string? ShortcutTarget(string path);
    bool LocalFile(string path);
    bool LocalDirectory(string path);
    IEnumerable<string> Directories(string parent);
    IEnumerable<string> Files(string folder, string pattern);
    IEnumerable<string> RecentIndexes(string folder);
    Stream OpenRead(string path);
    TImage? ExtractIcon(string file);
    TImage DecodePng(Stream stream);
}
