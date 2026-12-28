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
            foreach (var file in imported.Where(f => f.App == CustomApp))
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
                if (ValidKey(key) && Path.IsPathFullyQualified(path))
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

        public void Add(IEnumerable<string> paths)
        {
            var files = Load();
            foreach (var input in paths)
            {
                var path = Path.GetFullPath(input);
                if (!Allowed(path) || !File.Exists(path))
                    throw new IOException($"Недоступный файл — {path}");
                if (files.Values.Contains(path, StringComparer.OrdinalIgnoreCase)) continue;
                var key = KeyFor(path);
                if (files.TryGetValue(key, out var saved) && !SamePath(path, saved))
                    throw new IOException($"Этот путь уже занят другим файлом — {saved}");
                files[key] = path;
            }
            Save(files);
        }

        public void Forget(string key)
        {
            var files = Load();
            if (files.Remove(key)) Save(files);
        }

        public IEnumerable<Config> Scan()
        {
            foreach (var (key, path) in Load())
            {
                if (!Allowed(path)) continue;
                var file = new FileInfo(path);
                if (file.Exists) yield return new Config(CustomApp, key, key, path, file.Length);
            }
        }

        public Config Choose(Config file, string folder)
        {
            if (file.App != CustomApp || !ValidKey(file.Key))
                throw new InvalidDataException("Неверное имя пользовательского файла.");
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
            var target = Path.Combine(Path.GetFullPath(folder), Path.GetFileName(file.Key));
            if (!Allowed(target)) throw new IOException($"Нельзя записать файл — {target}");
            approved.Remove(file.Key);
            chosen[file.Key] = target;
            return file with { Path = target };
        }

        static bool SamePath(string? first, string second) =>
            string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

        public void Approve(IEnumerable<Config> files)
        {
            approved.Clear();
            var selection = files.Where(f => f.App == CustomApp).ToList();
            foreach (var file in selection)
            {
                if (file.ArchiveHash == null || !SamePath(Preview(file.Key)?.Path, file.Path))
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
