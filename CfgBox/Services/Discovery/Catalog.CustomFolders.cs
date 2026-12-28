using System.IO;

namespace CfgBox;

public sealed partial class Catalog
{
    sealed partial class CustomPaths
    {
        const string Watch = "@watch/";
        const string Skip = "@skip/";

        public void AddFolder(string input, string app)
        {
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(input));
            if (!PlainPath(root) || !Directory.Exists(root))
                throw new IOException($"Недоступная папка — {root}");
            if (Path.GetPathRoot(root) == root)
                throw new IOException("Выберите отдельную папку, а не весь диск.");

            var key = CustomKey.Root(app, KeyFor(root));
            var files = Load();
            if (files.TryGetValue(Watch + key, out var saved) && !SamePath(saved, root))
                throw new IOException($"Эта папка уже связана с другим путём — {saved}");

            var previous = files.Where(pair => pair.Key.StartsWith(Watch, StringComparison.Ordinal)
                && SamePath(pair.Value, root)).Select(pair => pair.Key[Watch.Length..]).ToList();
            foreach (var old in previous) RemoveGroup(files, old);
            files[Watch + key] = root;
            Save(files);
        }

        public void ForgetFolder(string key)
        {
            var files = Load();
            RemoveGroup(files, key);
            Save(files);
        }

        static void RemoveGroup(Dictionary<string, string> files, string group)
        {
            files.Remove(Watch + group);
            var contents = files.Keys.Where(key => CustomKey.Folder(key) == group ||
                key.StartsWith(Skip + group + "/", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var key in contents) files.Remove(key);
        }

        Config? Describe(string key, string path)
        {
            if (!ValidKey(key) || !Allowed(path)) return null;
            var app = CustomKey.Owner(key);
            if (!CustomKey.Matches(app, key)) return null;
            try
            {
                var info = new FileInfo(path);
                return info.Exists ? new Config(app, key, CustomKey.Label(key), path, info.Length) : null;
            }
            catch (Exception ex) when (Unavailable(ex)) { return null; }
        }

        IEnumerable<Config> ScanFolder(string group, string root, Dictionary<string, string> files)
        {
            if (!PlainPath(root) || !Directory.Exists(root)) yield break;
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };
            foreach (var path in Directory.EnumerateFiles(root, "*", options))
            {
                var relative = RelativeTo(root, path);
                if (relative == null) continue;
                var key = group + "/" + relative;
                if (files.ContainsKey(Skip + key)) continue;
                if (Describe(key, path) is { } file) yield return file;
            }
        }
    }
}
