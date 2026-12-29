using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace CfgBox;

internal sealed class WindowsIconPlatform : IIconPlatform<BitmapSource>
{
    public string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
    public string? SteamFile(string path) => Catalog.FindSteamFile(path);
    public bool LocalFile(string path) => Local(path) && File.Exists(path);
    public bool LocalDirectory(string path) => Local(path) && Directory.Exists(path);
    public IEnumerable<string> Directories(string parent) => Directory.EnumerateDirectories(parent);
    public IEnumerable<string> Files(string folder, string pattern) => Directory.EnumerateFiles(folder, pattern);
    public IEnumerable<string> RecentIndexes(string folder) =>
        new DirectoryInfo(folder).EnumerateFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => f.FullName);
    public Stream OpenRead(string path) => File.OpenRead(path);

    public string? RegistryPath(RegistryHive hive, string key, string? value = null)
    {
        var root = hive == RegistryHive.CurrentUser ? Registry.CurrentUser : Registry.LocalMachine;
        using var entry = root.OpenSubKey(key.Replace('/', '\\'));
        return (entry?.GetValue(value) as string)?.Trim('"');
    }

    public string[] PackageIds(string key)
    {
        using var packages = Registry.CurrentUser.OpenSubKey(key.Replace('/', '\\'));
        return packages?.GetSubKeyNames() ?? [];
    }

    public string? ShortcutTarget(string path)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null || Activator.CreateInstance(type) is not object shell) return null;
        object? shortcut = null;
        try
        {
            shortcut = ((dynamic)shell).CreateShortcut(path);
            return (string?)((dynamic)shortcut).TargetPath;
        }
        catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return null; }
        finally
        {
            if (shortcut != null) Marshal.ReleaseComObject(shortcut);
            Marshal.ReleaseComObject(shell);
        }
    }

    private static bool IsLocalDrive(string path)
    {
        if (!Path.IsPathFullyQualified(path) || !char.IsAsciiLetter(path[0])) return false;
        return new DriveInfo(path[..1]).DriveType is DriveType.Fixed or DriveType.Removable;
    }

    private static bool Local(string path)
    {
        if (!IsLocalDrive(path)) return false;
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            if (!Path.Exists(current) || (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return false;
        }
        return true;
    }

    public BitmapSource? ExtractIcon(string file)
    {
        if (PrivateExtractIconsW(file, 0, 64, 64, out var icon, IntPtr.Zero, 1, 0) != 1 || icon == IntPtr.Zero)
            return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally { DestroyIcon(icon); }
    }

    public BitmapSource DecodePng(Stream stream)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = stream;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = image.DecodePixelHeight = 64;
        image.EndInit();
        image.Freeze();
        return image;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PrivateExtractIconsW(string file, int index, int width, int height,
        out IntPtr icon, IntPtr ids, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
