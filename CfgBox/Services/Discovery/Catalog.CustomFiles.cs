using System.IO;
using System.Text.Json;

namespace CfgBox;

public sealed partial class Catalog
{
    sealed partial class CustomPaths
    {
        Dictionary<string, string>? cache;
        Dictionary<string, string> Saved => cache ??= Load();

        public void Remember(IEnumerable<Config> imported)
        {
            var files = Load();
            foreach (var file in imported.Where(f => f.IsCustom))
            {
                if (!Allowed(file.Path) || !File.Exists(file.Path)) continue;
                files[file.Key] = file.Path;
            }
            Save(files);
        }

        Dictionary<string, string> Load()
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(index) || !PlainPath(index)) return files;
            var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(index));
            if (saved == null) throw new InvalidDataException("Список добавленных файлов повреждён.");
            foreach (var (key, path) in saved)
                if (SafeRelative(key) && Path.IsPathFullyQualified(path))
                    files[key] = Path.GetFullPath(path);
            return files;
        }

        void Save(Dictionary<string, string> files)
        {
            if (!PlainPath(index)) throw new IOException("Папка списка файлов недоступна.");
            var folder = Path.GetDirectoryName(index)!;
            Directory.CreateDirectory(folder);
            var temp = Path.Combine(folder, Path.GetRandomFileName());
            try
            {
                using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                    JsonSerializer.Serialize(stream, files);
                File.Move(temp, index, overwrite: true);
                cache = files;
            }
            finally { File.Delete(temp); }
        }

        public void Add(IEnumerable<string> paths, string app)
        {
            var files = Load();
            foreach (var input in paths)
            {
                var path = Path.GetFullPath(input);
                if (!Allowed(path) || !File.Exists(path))
                    throw new IOException($"Недоступный файл — {path}");
                var key = CustomKey.File(app, KeyFor(path));
                var previous = files.Where(pair => SamePath(pair.Value, path)).Select(pair => pair.Key).ToList();
                foreach (var old in previous) files.Remove(old);
                if (files.TryGetValue(key, out var saved) && !SamePath(path, saved))
                    throw new IOException($"Этот путь уже занят другим файлом — {saved}");
                files[key] = path;
            }
            Save(files);
        }

        public void Forget(string key)
        {
            var files = Load();
            files.Remove(key);
            var folder = CustomKey.Folder(key);
            if (folder != null && files.TryGetValue(Watch + folder, out var root))
                files[Skip + key] = root;
            Save(files);
        }

        public IEnumerable<Config> Scan()
        {
            var files = Load();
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
            approved.Clear();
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

        bool MatchesPreview(Config file)
        {
            if (file.ArchiveHash == null || string.IsNullOrEmpty(file.Path)) return false;
            return SamePath(Preview(file.App, file.Key)?.Path, file.Path);
        }

        public void Approve(IEnumerable<Config> files)
        {
            approved.Clear();
            var selection = files.Where(f => f.IsCustom).ToList();
            foreach (var file in selection)
            {
                if (!MatchesPreview(file))
                    throw new InvalidDataException($"Проверьте путь для {file.Key}.");
            }
            foreach (var file in selection) approved[file.Key] = file;
        }

        public Config? Approved(Config file)
        {
            if (!approved.Remove(file.Key, out var confirmed)) return null;
            if (confirmed != file || !Allowed(file.Path)) return null;
            return file;
        }
    }
}
