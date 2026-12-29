using System.IO;
using Microsoft.Win32;

namespace CfgBox;

internal interface ISteamEnvironment
{
    SteamSettings Settings { get; }
    string ProgramFiles { get; }
    string? RegistryValue(string key, string name);
    bool PlainPath(string path);
    bool DirectoryExists(string path);
    bool FileExists(string path);
    IEnumerable<string> ReadLines(string path);
}

internal sealed class SteamEnvironment : ISteamEnvironment
{
    public SteamSettings Settings => SettingsLoader.Paths.Steam;
    public string ProgramFiles => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
    public string? RegistryValue(string key, string name) => Registry.GetValue(key, name, null) as string;
    public bool PlainPath(string path) => DiscoveryPaths.PlainPath(path);
    public bool DirectoryExists(string path) => Directory.Exists(path);
    public bool FileExists(string path) => File.Exists(path);
    public IEnumerable<string> ReadLines(string path) => File.ReadLines(path);
}
