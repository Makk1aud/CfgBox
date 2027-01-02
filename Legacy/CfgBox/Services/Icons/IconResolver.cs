using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace CfgBox;

internal sealed record IconRules(string AppPaths, string UserPrograms, Dictionary<string, IconSource[]> Apps);
internal sealed record IconSource(string Kind, string Path, string? Target = null, string? Key = null,
    string? Value = null, string? Package = null, string? Publisher = null, string? Indexes = null,
    string? Objects = null, string[]? Resources = null);

internal sealed class IconResolver<TImage>(IIconPlatform<TImage> platform) where TImage : class
{
    public TImage? Load(IconRules? settings, string app)
    {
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

    private TImage? LoadSource(IconRules settings, IconSource source)
    {
        var path = source.Path;
        return source.Kind switch
        {
            "steam" when Exe(path) => Executable(platform.SteamFile(path)),
            "versioned" when Exe(path) && Relative(source.Key) && Name(source.Package?.TrimEnd()) =>
                VersionedIcon(settings, source.Key!, source.Package!, path),
            "installed" when Exe(path) => Installed(settings, path),
            "registry" when Exe(path) && SoftwareKey(source.Key) =>
                Executable(platform.RegistryPath(RegistryHive.LocalMachine, source.Key!), path),
            "shortcut" when ValidShortcut(source) => StartMenu(path, source.Target!),
            "assets" when ValidAssets(source) => GameIcon(source),
            "store" when ValidPackage(source) => StoreLauncher(source),
            _ => null
        };
    }

    private static bool ValidShortcut(IconSource source) =>
        source.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) &&
        Name(source.Target) && Exe(source.Target!);

    private static bool ValidAssets(IconSource source) =>
        Relative(source.Indexes) && Relative(source.Objects) && source.Resources is { Length: > 0 };

    private static bool ValidPackage(IconSource source) =>
        SoftwareKey(source.Key) && Name(source.Package) && Name(source.Publisher) &&
        Name(source.Value) && source.Resources is { Length: > 0 };

    private static bool Name(string? part) => part is { Length: > 0 and <= 255 } &&
        part[^1] is not (' ' or '.') && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    private static bool Relative(string? path) => path is { Length: > 0 and <= 512 } && path.Split('/').All(Name);
    private static bool Exe(string path) => path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    private static bool SoftwareKey(string? key) =>
        Relative(key) && key!.StartsWith("Software/", StringComparison.OrdinalIgnoreCase);

    // A missing installation, broken registry entry or unreadable image is non-fatal.
    internal static T? Try<T>(Func<T?> read) where T : class
    {
        try { return read(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Security.SecurityException
            or ArgumentException or InvalidOperationException or NotSupportedException or FormatException
            or JsonException or ExternalException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    // Read known Start Menu shortcuts without starting the target or saving the shortcut.
    private TImage? StartMenu(string relative, string expectedExe)
    {
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var root = platform.Folder(folder);
            if (!Path.IsPathFullyQualified(root)) continue;
            var link = Path.GetFullPath(Path.Combine(root, relative));
            if (!platform.LocalFile(link)) continue;
            var target = Try(() => platform.ShortcutTarget(link));
            if (string.Equals(Path.GetFileName(target), expectedExe, StringComparison.OrdinalIgnoreCase)
                && Executable(target) is { } icon) return icon;
        }
        return null;
    }

    private TImage? VersionedIcon(IconRules settings, string folder, string prefix, string executable)
    {
        var local = platform.Folder(Environment.SpecialFolder.LocalApplicationData);
        string[] roots = [local, Path.Combine(local, settings.UserPrograms),
            platform.Folder(Environment.SpecialFolder.ProgramFiles)];
        foreach (var root in roots)
        {
            var parent = Path.GetFullPath(Path.Combine(root, folder));
            if (!platform.LocalDirectory(parent)) continue;
            var versions = platform.Directories(parent)
                .Where(dir => Path.GetFileName(dir).StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            foreach (var dir in versions.OrderDescending())
                if (Executable(dir, executable) is { } icon) return icon;
        }
        return null;
    }

    private TImage? Installed(IconRules settings, string relative)
    {
        var registered = RegisteredIcon(settings.AppPaths, Path.GetFileName(relative));
        if (registered != null) return registered;

        if (Relative(settings.UserPrograms))
        {
            var local = platform.Folder(Environment.SpecialFolder.LocalApplicationData);
            var icon = Executable(local, Path.Combine(settings.UserPrograms, relative));
            if (icon != null) return icon;
        }

        return Executable(platform.Folder(Environment.SpecialFolder.ProgramFiles), relative)
            ?? Executable(platform.Folder(Environment.SpecialFolder.ProgramFilesX86), relative);
    }

    private TImage? RegisteredIcon(string key, string name)
    {
        if (!SoftwareKey(key)) return null;
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            var target = Try(() => platform.RegistryPath(hive, key + "/" + name));
            if (!string.Equals(Path.GetFileName(target), name, StringComparison.OrdinalIgnoreCase)) continue;
            if (Executable(target) is { } icon) return icon;
        }
        return null;
    }

    private TImage? Executable(string? root, string relative = "") => Try(() =>
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root)) return null;
        var file = Path.GetFullPath(Path.Combine(root, relative));
        return Exe(file) && platform.LocalFile(file) ? platform.ExtractIcon(file) : null;
    });

    private TImage? GameIcon(IconSource source)
    {
        var assets = Path.Combine(platform.Folder(Environment.SpecialFolder.ApplicationData), source.Path);
        if (!platform.LocalDirectory(assets)) return null;
        var indexes = Path.Combine(assets, source.Indexes!);
        if (!platform.LocalDirectory(indexes)) return null;
        foreach (var index in platform.RecentIndexes(indexes).Take(8))
        {
            if (Try(() => ReadIndex(index, assets, source)) is { } image) return image;
        }
        return null;
    }

    private TImage? ReadIndex(string index, string assets, IconSource source)
    {
        if (!platform.LocalFile(index)) return null;
        using var stream = platform.OpenRead(index);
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

    private TImage? StoreLauncher(IconSource source)
    {
        foreach (var id in platform.PackageIds(source.Key!))
        {
            if (!MatchesPackage(id, source)) continue;
            var root = platform.RegistryPath(RegistryHive.CurrentUser, source.Key + "/" + id, source.Value);
            if (root == null || !platform.LocalDirectory(root)) continue;
            var assets = Path.Combine(root, source.Path);
            if (FindLogo(assets, source.Resources!) is { } icon) return icon;
        }
        return null;
    }

    private static bool MatchesPackage(string id, IconSource source) =>
        id.StartsWith(source.Package + "_", StringComparison.OrdinalIgnoreCase) &&
        id.EndsWith("_" + source.Publisher, StringComparison.OrdinalIgnoreCase);

    private TImage? FindLogo(string assets, string[] prefixes)
    {
        if (!platform.LocalDirectory(assets)) return null;
        foreach (var prefix in prefixes.Where(Name))
        foreach (var file in platform.Files(assets, prefix + "*.png"))
            if (Png(file) is { } icon) return icon;
        return null;
    }

    private TImage? Png(string file) => Try(() =>
    {
        if (!platform.LocalFile(file)) return null;
        using var stream = platform.OpenRead(file);
        if (stream.Length > 1024 * 1024) return null;
        return platform.DecodePng(stream);
    });
}
