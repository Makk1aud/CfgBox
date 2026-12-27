using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace CfgBox;

public static class InstalledIcons
{
    public static BitmapSource? Load(string app) => Try(() => app switch
    {
        "Counter-Strike 2" => Executable(Catalog.FindCsExecutable()),
        "OBS Studio" => Executable(RegistryPath(@"HKEY_LOCAL_MACHINE\SOFTWARE\OBS Studio"), @"bin\64bit\obs64.exe")
            ?? Installed("obs64.exe", @"obs-studio\bin\64bit\obs64.exe")
            ?? Installed("obs32.exe", @"obs-studio\bin\32bit\obs32.exe")
            ?? StartMenu(@"OBS Studio\OBS Studio (64bit).lnk", "obs64.exe")
            ?? Executable(RegistryPath(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
                @"steamapps\common\OBS Studio\bin\64bit\obs64.exe"),
        "Visual Studio Code" => Installed("Code.exe", @"Microsoft VS Code\Code.exe")
            ?? StartMenu(@"Visual Studio Code\Visual Studio Code.lnk", "Code.exe")
            ?? StartMenu("Visual Studio Code.lnk", "Code.exe"),
        "Minecraft" => Try(GameIcon) ?? Installed("MinecraftLauncher.exe", @"Minecraft Launcher\MinecraftLauncher.exe")
            ?? StartMenu(@"Minecraft Launcher\Minecraft Launcher.lnk", "MinecraftLauncher.exe") ?? Try(StoreLauncher),
        _ => null
    });

    // A missing installation, broken registry entry or unreadable image is non-fatal.
    private static T? Try<T>(Func<T?> read) where T : class
    {
        try { return read(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException
            or ArgumentException or InvalidOperationException or NotSupportedException or FormatException
            or JsonException or ExternalException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static string? RegistryPath(string key, string? name = null) =>
        Try(() => (Registry.GetValue(key, name, null) as string)?.Trim('"'));

    // Read known Start Menu shortcuts without starting the target or saving the shortcut.
    private static BitmapSource? StartMenu(string relative, string expectedExe)
    {
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var link = Path.Combine(Environment.GetFolderPath(folder), relative);
            if (!Local(link) || !File.Exists(link)) continue;
            var target = Try(() => ShortcutTarget(link));
            if (string.Equals(Path.GetFileName(target), expectedExe, StringComparison.OrdinalIgnoreCase)
                && Executable(target) is { } icon) return icon;
        }
        return null;
    }

    private static string? ShortcutTarget(string path)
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

    private static BitmapSource? Installed(string name, string relative)
    {
        var key = @"\Software\Microsoft\Windows\CurrentVersion\App Paths\" + name;
        return Executable(RegistryPath("HKEY_CURRENT_USER" + key))
            ?? Executable(RegistryPath("HKEY_LOCAL_MACHINE" + key))
            ?? Executable(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\" + relative)
            ?? Executable(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), relative)
            ?? Executable(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), relative);
    }

    private static bool Local(string path) => Path.IsPathFullyQualified(path) && char.IsAsciiLetter(path[0])
        && new DriveInfo(path[..1]).DriveType is DriveType.Fixed or DriveType.Removable;

    private static BitmapSource? Executable(string? root, string relative = "") => Try(() =>
    {
        if (string.IsNullOrWhiteSpace(root) || !Local(root)) return null;
        var file = Path.Combine(root, relative);
        if (!file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) return null;
        if (PrivateExtractIconsW(file, 0, 64, 64, out var icon, IntPtr.Zero, 1, 0) != 1 || icon == IntPtr.Zero)
            return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally { DestroyIcon(icon); }
    });

    private static BitmapSource? GameIcon()
    {
        var assets = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "assets");
        if (!Local(assets)) return null;
        var indexes = new DirectoryInfo(Path.Combine(assets, "indexes"));
        if (!indexes.Exists) return null;
        foreach (var index in indexes.EnumerateFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).Take(8))
        {
            var image = Try(() =>
            {
                using var stream = index.OpenRead();
                if (stream.Length > 8 * 1024 * 1024) return null;
                using var json = JsonDocument.Parse(stream);
                if (!json.RootElement.TryGetProperty("objects", out var objects)) return null;
                foreach (var size in new[] { 64, 128, 48, 32, 16 })
                {
                    if (!objects.TryGetProperty($"icons/icon_{size}x{size}.png", out var item) ||
                        !item.TryGetProperty("hash", out var property) ||
                        property.GetString() is not { Length: 40 } hash || !hash.All(char.IsAsciiHexDigit)) continue;
                    var png = Png(Path.Combine(assets, "objects", hash[..2], hash));
                    if (png != null) return png;
                }
                return null;
            });
            if (image != null) return image;
        }
        return null;
    }

    private static BitmapSource? StoreLauncher()
    {
        const string repository = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        using var packages = Registry.CurrentUser.OpenSubKey(repository);
        if (packages == null) return null;
        foreach (var id in packages.GetSubKeyNames().Where(n =>
            n.StartsWith("Microsoft.4297127D64EC6_", StringComparison.OrdinalIgnoreCase) &&
            n.EndsWith("_8wekyb3d8bbwe", StringComparison.OrdinalIgnoreCase)))
        {
            using var package = packages.OpenSubKey(id);
            if (package?.GetValue("PackageRootFolder") is not string root || !Local(root)) continue;
            var assets = Path.Combine(root, "Assets");
            if (!Directory.Exists(assets)) continue;
            foreach (var pattern in new[] { "Square44x44Logo*.png", "SmallLogo*.png", "Square150x150Logo*.png", "StoreLogo*.png" })
                foreach (var file in Directory.EnumerateFiles(assets, pattern))
                    if (Png(file) is { } icon) return icon;
        }
        return null;
    }

    private static BitmapSource? Png(string file) => Try(() =>
    {
        using var stream = File.OpenRead(file);
        if (stream.Length > 1024 * 1024) return null;
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = stream;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = image.DecodePixelHeight = 64;
        image.EndInit();
        image.Freeze();
        return image;
    });

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PrivateExtractIconsW(string file, int index, int width, int height,
        out IntPtr icon, IntPtr ids, uint count, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
