using System.IO;

namespace CfgBox;

public sealed partial class Catalog
{
    public const string CustomApp = "Мои файлы";
    readonly CustomPaths custom;

    public void AddCustomFiles(IEnumerable<string> paths, string app = CustomApp) =>
        custom.Add(paths, SupportedOwner(app));

    public void AddCustomFolder(string path, string app = CustomApp) =>
        custom.AddFolder(path, SupportedOwner(app));

    string SupportedOwner(string app)
    {
        if (app == CustomApp) return app;
        if (apps.TryGetValue(app, out var definition)) return definition.Name;
        throw new InvalidDataException("Выберите приложение из каталога.");
    }

    public void ForgetCustomFolder(string key) => custom.ForgetFolder(key);
    public Config RefreshDestination(Config file) => custom.Refresh(file);
    public void RememberImports(IEnumerable<Config> files) => custom.Remember(files);
    public void ForgetCustomFile(string key) => custom.Forget(key);
    public Config ChooseFolder(Config file, string folder) => custom.Choose(file, folder);
    public void ApproveCustomFiles(IEnumerable<Config> files) => custom.Approve(files);

    internal Config? ResolveApproved(Config file) =>
        file.IsCustom ? custom.Approved(file) : Resolve(file.App, file.Key);

    internal Config ForBackup(Config file) =>
        file.IsCustom ? file with { Key = CustomKey.File(file.App, custom.KeyFor(file.Path)) } : file;

    sealed partial class CustomPaths
    {
        readonly Dictionary<string, string> roots;
        readonly string index;
        readonly bool searchDrives;
        readonly Dictionary<string, string> chosen = [];
        readonly Dictionary<string, Config> approved = [];

        public CustomPaths(Dictionary<string, string> folders, string? profile, string? desktop)
        {
            roots = new(folders);
            if (profile != null) roots["Profile"] = profile;
            if (desktop != null) roots["Desktop"] = desktop;
            searchDrives = profile != null;
            index = Path.GetFullPath(SettingsLoader.Paths.CustomFiles, roots["Local"]);
        }

        public string KeyFor(string path)
        {
            var key = PortableKey(Path.GetFullPath(path));
            if (!ValidKey(key)) throw new InvalidDataException($"Неподдерживаемый путь — {path}");
            return key;
        }

        string PortableKey(string path)
        {
            foreach (var library in SteamLibraries(roots["Steam"]))
                if (RelativeTo(library, path) is { } file && file.Contains('/'))
                    return "Library/" + file;

            foreach (var (name, root) in roots.OrderByDescending(pair => pair.Value.Length))
                if (RelativeTo(root, path) is { } relative) return name + "/" + relative;

            return "Disk/" + path[0] + "/" + path[3..].Replace('\\', '/');
        }

        static string? RelativeTo(string root, string path)
        {
            if (!Path.IsPathFullyQualified(root)) return null;
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            return SafeRelative(relative) ? relative : null;
        }

        static bool ValidKey(string key) =>
            key.Length <= 1024 && key.Contains('/') && SafeRelative(key);

        bool Allowed(string path)
        {
            if (!PlainPath(path) || Directory.Exists(path)) return false;
            return !string.Equals(path, index, StringComparison.OrdinalIgnoreCase);
        }

        public Config? Preview(string app, string key)
        {
            if (!ValidKey(key) || !CustomKey.Matches(app, key)) return null;
            var path = Destination(key);
            if (path == null || !Allowed(path)) path = "";
            return new Config(app, key, CustomKey.Label(key), path, 0);
        }

        string? Destination(string key)
        {
            var group = CustomKey.Folder(key);
            if (group != null && chosen.TryGetValue(group, out var folder))
                return Path.Combine(folder, Native(CustomKey.Relative(key)));
            if (chosen.TryGetValue(key, out var target)) return target;
            return Suggest(key);
        }

        string? Suggest(string key)
        {
            if (Saved.TryGetValue(key, out var saved) && Allowed(saved)) return saved;
            var parts = CustomKey.Portable(key).Split('/', 2);
            if (parts.Length < 2) return null;
            var relative = Native(parts[1]);
            if (parts[0] == "Disk") return FindOnDisk(relative);
            if (parts[0] == "Library")
                return FindLibraryPath(roots["Steam"], relative, File.Exists)
                    ?? FindLibraryPath(roots["Steam"], relative, path => Directory.Exists(Path.GetDirectoryName(path)));
            if (!roots.TryGetValue(parts[0], out var root)) return null;
            return Path.IsPathFullyQualified(root) ? Path.Combine(root, relative) : null;
        }

        string? FindOnDisk(string relative)
        {
            if (!searchDrives || relative.Length < 3) return null;
            if (!char.IsAsciiLetter(relative[0]) || relative[1] != Path.DirectorySeparatorChar) return null;
            var matches = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed)
                .Select(d => Path.Combine(d.Name, relative[2..]))
                .Where(path => Allowed(path) && File.Exists(path)).Take(2).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }
    }
}
