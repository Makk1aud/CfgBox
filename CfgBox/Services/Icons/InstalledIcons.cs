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
    private sealed record Settings(string AppPaths, string UserPrograms, Dictionary<string, Source[]> Apps);
    private sealed record Source(string Kind, string Path, string? Target = null, string? Key = null,
        string? Value = null, string? Package = null, string? Publisher = null, string? Indexes = null,
        string? Objects = null, string[]? Resources = null);

    private static readonly Lazy<Settings?> Rules = new(() => Try(() => SettingsLoader.Read<Settings>("icons.json")));

    public static bool Supports(string name) => Rules.Value?.Apps?.ContainsKey(name) == true;

    public static BitmapSource? Load(string app)
    {
        var settings = Rules.Value;
        if (settings?.Apps == null) return null;
        var sources = settings.Apps.GetValueOrDefault(app);
        if (sources == null) return null;
        foreach (var source in sources)
        {
            if (source == null || !Relative(source.Path)) continue;
            if (Try(() => LoadSource(settings, source)) is { } icon) return icon;
        }
        return null;
    }

    private static BitmapSource? LoadSource(Settings settings, Source source)
    {
        var path = source.Path;
        return source.Kind switch
        {
            "steam" when Exe(path) => Executable(Catalog.FindSteamFile(path)),
            "versioned" when Exe(path) && Relative(source.Key) && Name(source.Package?.TrimEnd()) =>
                VersionedIcon(settings, source.Key!, source.Package!, path),
            "installed" when Exe(path) => Installed(settings, path),
            "registry" when Exe(path) && SoftwareKey(source.Key) =>
                Executable(RegistryPath(Registry.LocalMachine, source.Key!), path),
            "shortcut" when ValidShortcut(source) => StartMenu(path, source.Target!),
            "assets" when ValidAssets(source) => GameIcon(source),
            "store" when ValidPackage(source) => StoreLauncher(source),
            _ => null
        };
    }

    private static bool ValidShortcut(Source source) =>
        source.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) &&
        Name(source.Target) && Exe(source.Target!);

    private static bool ValidAssets(Source source) =>
        Relative(source.Indexes) && Relative(source.Objects) && source.Resources is { Length: > 0 };

    private static bool ValidPackage(Source source) =>
        SoftwareKey(source.Key) && Name(source.Package) && Name(source.Publisher) &&
        Name(source.Value) && source.Resources is { Length: > 0 };

    private static bool Name(string? part) => part is { Length: > 0 and <= 255 } &&
        part[^1] is not (' ' or '.') && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    private static bool Relative(string? path) => path is { Length: > 0 and <= 512 } && path.Split('/').All(Name);
    private static bool Exe(string path) => path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    private static bool SoftwareKey(string? key) =>
        Relative(key) && key!.StartsWith("Software/", StringComparison.OrdinalIgnoreCase);

    // A missing installation, broken registry entry or unreadable image is non-fatal.
    private static T? Try<T>(Func<T?> read) where T : class
    {
        try { return read(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Security.SecurityException
            or ArgumentException or InvalidOperationException or NotSupportedException or FormatException
            or JsonException or ExternalException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static string? RegistryPath(RegistryKey hive, string key) => Try(() =>
    {
        using var entry = hive.OpenSubKey(key.Replace('/', '\\'));
        return (entry?.GetValue(null) as string)?.Trim('"');
    });

    // Read known Start Menu shortcuts without starting the target or saving the shortcut.
    private static BitmapSource? StartMenu(string relative, string expectedExe)
    {
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var root = Environment.GetFolderPath(folder);
            if (!Path.IsPathFullyQualified(root)) continue;
            var link = Path.GetFullPath(Path.Combine(root, relative));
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

    private static BitmapSource? VersionedIcon(Settings settings, string folder, string prefix, string executable)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] roots = [local, Path.Combine(local, settings.UserPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)];
        foreach (var root in roots)
        {
            var parent = Path.GetFullPath(Path.Combine(root, folder));
            if (!Local(parent) || !Directory.Exists(parent)) continue;
            var versions = Directory.EnumerateDirectories(parent)
                .Where(dir => Path.GetFileName(dir).StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            foreach (var dir in versions.OrderDescending())
                if (Executable(dir, executable) is { } icon) return icon;
        }
        return null;
    }

    private static BitmapSource? Installed(Settings settings, string relative)
    {
        var registered = RegisteredIcon(settings.AppPaths, Path.GetFileName(relative));
        if (registered != null) return registered;

        if (Relative(settings.UserPrograms))
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var icon = Executable(local, Path.Combine(settings.UserPrograms, relative));
            if (icon != null) return icon;
        }

        return Executable(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), relative)
            ?? Executable(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), relative);
    }

    private static BitmapSource? RegisteredIcon(string key, string name)
    {
        if (!SoftwareKey(key)) return null;
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            var target = RegistryPath(hive, key + "/" + name);
            if (!string.Equals(Path.GetFileName(target), name, StringComparison.OrdinalIgnoreCase)) continue;
            if (Executable(target) is { } icon) return icon;
        }
        return null;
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

    private static bool IsLocalExecutable(string file) => Exe(file) && Local(file) && File.Exists(file);

    private static BitmapSource? Executable(string? root, string relative = "") => Try(() =>
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root)) return null;
        var file = Path.GetFullPath(Path.Combine(root, relative));
        if (!IsLocalExecutable(file)) return null;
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

    private static BitmapSource? GameIcon(Source source)
    {
        var assets = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), source.Path);
        if (!Local(assets)) return null;
        var indexes = new DirectoryInfo(Path.Combine(assets, source.Indexes!));
        if (!Local(indexes.FullName) || !indexes.Exists) return null;
        foreach (var index in indexes.EnumerateFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).Take(8))
        {
            if (Try(() => ReadIndex(index, assets, source)) is { } image) return image;
        }
        return null;
    }

    private static BitmapSource? ReadIndex(FileInfo index, string assets, Source source)
    {
        if (!Local(index.FullName)) return null;
        using var stream = index.OpenRead();
        if (stream.Length > 8 * 1024 * 1024) return null;
        using var json = JsonDocument.Parse(stream);
        if (!json.RootElement.TryGetProperty("objects", out var objects)) return null;

        foreach (var resource in source.Resources!)
        {
            var hash = IconHash(objects, resource);
            if (hash == null) continue;
            var file = Path.Combine(assets, source.Objects!, hash[..2], hash);
            if (Png(file) is { } image) return image;
        }
        return null;
    }

    private static string? IconHash(JsonElement objects, string resource)
    {
        if (!Relative(resource) || !resource.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return null;
        if (!objects.TryGetProperty(resource, out var item)) return null;
        if (!item.TryGetProperty("hash", out var property)) return null;
        var hash = property.GetString();
        return hash is { Length: 40 } && hash.All(char.IsAsciiHexDigit) ? hash : null;
    }

    private static BitmapSource? StoreLauncher(Source source)
    {
        using var packages = Registry.CurrentUser.OpenSubKey(source.Key!.Replace('/', '\\'));
        if (packages == null) return null;
        foreach (var id in packages.GetSubKeyNames())
        {
            if (!MatchesPackage(id, source)) continue;
            using var package = packages.OpenSubKey(id);
            if (package?.GetValue(source.Value) is not string root || !Local(root)) continue;
            var assets = Path.Combine(root, source.Path);
            if (FindLogo(assets, source.Resources!) is { } icon) return icon;
        }
        return null;
    }

    private static bool MatchesPackage(string id, Source source) =>
        id.StartsWith(source.Package + "_", StringComparison.OrdinalIgnoreCase) &&
        id.EndsWith("_" + source.Publisher, StringComparison.OrdinalIgnoreCase);

    private static BitmapSource? FindLogo(string assets, string[] prefixes)
    {
        if (!Local(assets) || !Directory.Exists(assets)) return null;
        foreach (var prefix in prefixes.Where(Name))
        foreach (var file in Directory.EnumerateFiles(assets, prefix + "*.png"))
            if (Png(file) is { } icon) return icon;
        return null;
    }

    private static BitmapSource? Png(string file) => Try(() =>
    {
        if (!Local(file)) return null;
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
