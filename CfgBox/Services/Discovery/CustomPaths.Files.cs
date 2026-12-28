using System.IO;
using static CfgBox.DiscoveryPaths;

namespace CfgBox;

internal sealed partial class CustomPaths
{
    public void Remember(IEnumerable<Config> imported)
    {
        var files = index.ReadForUpdate();
        foreach (var file in imported.Where(f => f.IsCustom))
        {
            if (!Allowed(file.Path) || !File.Exists(file.Path)) continue;
            files[file.Key] = file.Path;
        }
        index.Save(files);
    }

    public void Add(IEnumerable<string> paths, string app)
    {
        var files = index.ReadForUpdate();
        // Multiple keys can refer to the same file after an import. Build the reverse map once.
        var byPath = files.ToLookup(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var input in paths)
        {
            var path = Path.GetFullPath(input);
            if (!added.Add(path)) continue;
            if (!Allowed(path) || !File.Exists(path))
                throw new IOException($"Недоступный файл — {path}");
            var key = CustomKey.File(app, KeyFor(path));
            foreach (var old in byPath[path]) files.Remove(old);
            if (files.TryGetValue(key, out var saved) && !SamePath(path, saved))
                throw new IOException($"Этот путь уже занят другим файлом — {saved}");
            files[key] = path;
        }
        index.Save(files);
    }

    public void Forget(string key)
    {
        var files = index.ReadForUpdate();
        files.Remove(key);
        var folder = CustomKey.Folder(key);
        if (folder != null && files.TryGetValue(Watch + folder, out var root))
            files[Skip + key] = root;
        index.Save(files);
    }

    public IEnumerable<Config> Scan()
    {
        var files = index.ReadForScan();
        foreach (var (key, path) in files)
        {
            if (key.StartsWith(Skip, StringComparison.Ordinal)) continue;
            if (key.StartsWith(Watch, StringComparison.Ordinal))
            {
                foreach (var child in ScanFolder(key[Watch.Length..], path, files))
                    yield return child;
            }
            else if (Describe(key, path) is { } file) yield return file;
        }
    }

    static bool CanChooseDestination(Config file) =>
        file.IsCustom && ValidKey(file.Key) && CustomKey.Matches(file.App, file.Key);

    public Config Choose(Config file, string folder)
    {
        if (!CanChooseDestination(file))
            throw new InvalidDataException("Неверное имя пользовательского файла.");
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
        var root = Path.GetFullPath(folder);
        var target = Path.Combine(root, Native(CustomKey.Relative(file.Key)));
        if (!Allowed(target)) throw new IOException($"Нельзя записать файл — {target}");
        if (file.FolderKey is { } group) chosen[group] = root;
        else chosen[file.Key] = target;
        return file with { Path = target };
    }

    public Config Refresh(Config file)
    {
        if (!file.IsCustom) return file;
        var target = Preview(file.App, file.Key);
        return file with { Path = target?.Path ?? "" };
    }

    static bool SamePath(string? first, string second) =>
        string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    internal bool MatchesPreview(Config file)
    {
        if (file.ArchiveHash == null || string.IsNullOrEmpty(file.Path)) return false;
        return SamePath(Preview(file.App, file.Key)?.Path, file.Path);
    }
}
