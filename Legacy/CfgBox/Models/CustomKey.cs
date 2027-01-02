using System.IO;

namespace CfgBox;

// Store a portable root and the exact boundary between it and the folder contents.
// Old "Мои файлы" entries already contain just a portable path.
internal static class CustomKey
{
    const string FilePrefix = "@file/";
    const string FolderPrefix = "@folder/";

    internal static bool IsCustom(string app, string key) =>
        app == Catalog.CustomApp || key.StartsWith(FilePrefix, StringComparison.Ordinal)
            || key.StartsWith(FolderPrefix, StringComparison.Ordinal);

    internal static string File(string app, string portable) =>
        Checked(app == Catalog.CustomApp ? portable : $"{FilePrefix}{app}/{portable}");

    internal static string Root(string app, string portable) =>
        Checked($"{FolderPrefix}{app}/{portable.Split('/').Length}/{portable}");

    internal static string Checked(string key)
    {
        if (key.Length > 1024 || !Catalog.SafeRelative(key))
            throw new InvalidDataException($"Недопустимый путь — {key}");
        return key;
    }

    internal static string? Folder(string key)
    {
        if (!key.StartsWith(FolderPrefix, StringComparison.Ordinal)) return null;
        var parts = key.Split('/');
        if (parts.Length < 6 || !int.TryParse(parts[2], out var count)) return null;
        if (count < 2 || count > parts.Length - 4) return null;
        return string.Join('/', parts, 0, count + 3);
    }

    internal static string Owner(string key) =>
        IsCustom("", key) ? key.Split('/')[1] : Catalog.CustomApp;

    internal static string Portable(string key)
    {
        if (key.StartsWith(FilePrefix, StringComparison.Ordinal)) return key.Split('/', 3)[2];
        if (key.StartsWith(FolderPrefix, StringComparison.Ordinal)) return key.Split('/', 4)[3];
        return key;
    }

    internal static bool Matches(string app, string key)
    {
        if (Owner(key) != app) return false;
        if (key.StartsWith(FolderPrefix, StringComparison.Ordinal)) return Folder(key) != null;
        return !key.StartsWith(FilePrefix, StringComparison.Ordinal) || key.Split('/').Length >= 4;
    }

    internal static string Relative(string key) =>
        Folder(key) is { } folder ? key[(folder.Length + 1)..] : Path.GetFileName(key);

    internal static string Label(string key) =>
        Folder(key) is { } folder ? Path.GetFileName(folder) + "/" + Relative(key) : Portable(key);
}
