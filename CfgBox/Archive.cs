using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace CfgBox;

public static class Archive
{
    const int FileLimit = 64 * 1024 * 1024;
    const int TotalLimit = 512 * 1024 * 1024;
    const int ManifestLimit = 4 * 1024 * 1024;
    const int CountLimit = 4096;

    record Item(string App, string Key, long Size, string Sha256);
    record Manifest(int Version, List<Item> Files);
    static string EntryName(int index) => $"data/{index:D5}.bin";
    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    static void CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 255 ||
            name.EndsWith('.') || name.EndsWith(' ') ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidDataException("Недопустимое имя в архиве.");
    }

    static void CheckManifest(Manifest? manifest)
    {
        if (manifest is not { Version: 1, Files.Count: > 0 and <= CountLimit })
            throw new InvalidDataException("Нужен архив CfgBox версии 1 с файлами настроек.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var item in manifest.Files)
        {
            if (item is null || item.Key is null || item.Key.Length > 1024 ||
                item.Sha256?.Length != 64 || !item.Sha256.All(char.IsAsciiHexDigit))
                throw new InvalidDataException("Повреждено описание файла в архиве.");
            CheckName(item.App);
            foreach (var part in item.Key.Split('/')) CheckName(part);
            if (!seen.Add(item.App + "/" + item.Key))
                throw new InvalidDataException("В архиве есть дубликаты настроек.");
            if (item.Size is < 0 or > FileLimit || (total += item.Size) > TotalLimit)
                throw new InvalidDataException("Допустимо до 64 МиБ на файл и 512 МиБ на архив.");
        }
    }

    // Never extract by ZIP path. Only the local catalog can supply a destination.
    static byte[] ReadBytes(ZipArchiveEntry entry, long size)
    {
        if (entry.Length != size) throw new InvalidDataException("Размер файла не совпадает.");
        using var input = entry.Open();
        var bytes = new byte[checked((int)size)];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1) throw new InvalidDataException("Превышен размер файла.");
        return bytes;
    }

    static List<Item> ReadIndex(ZipArchive archive)
    {
        var header = archive.GetEntry("manifest.json");
        if (header is null || header.Length is < 1 or > ManifestLimit)
            throw new InvalidDataException("Не найден корректный манифест CfgBox.");
        Manifest? manifest;
        try { manifest = JsonSerializer.Deserialize<Manifest>(ReadBytes(header, header.Length)); }
        catch (JsonException ex) { throw new InvalidDataException("Ошибка чтения манифеста.", ex); }
        CheckManifest(manifest);
        var files = manifest!.Files;
        if (archive.Entries.Count != files.Count + 1)
            throw new InvalidDataException("Состав архива не соответствует манифесту.");
        for (int i = 0; i < files.Count; i++)
            if (archive.GetEntry(EntryName(i))?.Length != files[i].Size)
                throw new InvalidDataException("Состав архива не соответствует манифесту.");
        return files;
    }

    static void Visit(string zip, Action<Item, byte[]> process)
    {
        using var archive = ZipFile.OpenRead(zip);
        var files = ReadIndex(archive);
        for (int i = 0; i < files.Count; i++)
        {
            var item = files[i];
            var entry = archive.GetEntry(EntryName(i))
                ?? throw new InvalidDataException("В архиве отсутствует файл.");
            var bytes = ReadBytes(entry, item.Size);
            if (!Same(Hash(bytes), item.Sha256))
                throw new InvalidDataException($"Файл повреждён: {item.Key}");
            process(item, bytes);
        }
    }

    // History needs only the index. Opening a backup still verifies every payload.
    internal static List<Config> Describe(string zip, Catalog catalog)
    {
        using var archive = ZipFile.OpenRead(zip);
        return ReadIndex(archive).Select(item =>
        {
            var local = catalog.Resolve(item.App, item.Key);
            return new Config(item.App, item.Key, local?.Label ?? item.Key, local?.Path ?? "", item.Size);
        }).ToList();
    }

    public static List<Config> Read(string zip, Catalog catalog)
    {
        var result = new List<Config>();
        Visit(zip, (item, _) =>
        {
            var local = catalog.Resolve(item.App, item.Key);
            result.Add(new Config(item.App, item.Key, local?.Label ?? item.Key, local?.Path ?? "", item.Size)
                { ArchiveHash = item.Sha256 });
        });
        return result;
    }

    static byte[] ReadLocal(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > FileLimit)
            throw new InvalidDataException($"Размер файла превышает 64 МиБ: {path}");
        var data = new byte[(int)stream.Length];
        stream.ReadExactly(data);
        return data;
    }

    static void DeleteTemporary(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void Export(string zip, IReadOnlyList<Config> files) => Save(zip, files, true);

    static Dictionary<string, string> Save(string zip, IReadOnlyList<Config> files, bool overwrite)
    {
        if (files.Count is 0 or > CountLimit)
            throw new InvalidDataException($"Выберите от 1 до {CountLimit} файлов.");
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var manifest = new Manifest(1, []);
        var target = Path.GetFullPath(zip);
        if (!Same(Path.GetExtension(target), ".zip"))
            throw new InvalidDataException("Сохраните архив с расширением .zip.");
        var temp = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
        bool created = false;
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                created = true;
                using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
                {
                    long total = 0;
                    foreach (var file in files)
                    {
                        if (Same(Path.GetFullPath(file.Path), target) || hashes.ContainsKey(file.Path))
                            throw new InvalidDataException("Совпадение путей файлов.");
                        var bytes = ReadLocal(file.Path);
                        if ((total += bytes.Length) > TotalLimit)
                            throw new InvalidDataException("Общий размер файлов превышает 512 МиБ.");
                        var digest = Hash(bytes);
                        hashes.Add(file.Path, digest);
                        using var stream = archive.CreateEntry(EntryName(manifest.Files.Count)).Open();
                        stream.Write(bytes);
                        manifest.Files.Add(new Item(file.App, file.Key, bytes.Length, digest));
                    }
                    CheckManifest(manifest);
                    using var header = archive.CreateEntry("manifest.json").Open();
                    JsonSerializer.Serialize(header, manifest);
                }
                output.Flush(true);
            }
            Visit(temp, (_, _) => { });
            File.Move(temp, target, overwrite);
            created = false;
            return hashes;
        }
        finally { if (created) DeleteTemporary(temp); }
    }

    record Change(Config File, string? Staged, string? Original);

    static string BackupPath(string directory)
    {
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, $"CfgBox_{DateTime.Now:yyyy-MM-dd_HH-mm-ss_fff}_{Guid.NewGuid():N}.zip");
    }

    public static string DeleteSettings(string app, IReadOnlyList<Config> confirmed, Catalog catalog, string backupDir,
        IReadOnlyList<Config>? preview = null)
    {
        var files = catalog.Scan().Where(f => f.App == app).ToList();
        if (files.Count == 0 || !files.SequenceEqual(confirmed))
            throw new InvalidDataException("Список настроек изменился. Обновите список и проверьте файлы ещё раз.");

        return DeleteWithBackup(files, backupDir, catalog, preview);
    }

    public static string DeleteConfig(Config confirmed, Catalog catalog, string backupDir,
        IReadOnlyList<Config>? preview = null)
    {
        var file = catalog.Scan().FirstOrDefault(f => f == confirmed)
            ?? throw new InvalidDataException("Конфиг изменился или недоступен. Обновите список и проверьте файл ещё раз.");
        return DeleteWithBackup([file], backupDir, catalog, preview);
    }

    static string DeleteWithBackup(IReadOnlyList<Config> selected, string backupDir, Catalog catalog,
        IReadOnlyList<Config>? preview)
    {
        var files = catalog.DeletionFiles(selected);
        if (preview != null && !files.SequenceEqual(preview))
            throw new IOException("Состав файлов изменился. Обновите список и проверьте его ещё раз.");
        var changes = files.Select(f => new Change(f, null,
            Path.Combine(Path.GetDirectoryName(f.Path)!, Path.GetRandomFileName()))).ToList();
        var backup = BackupPath(backupDir);
        var hashes = Save(backup, files, false);
        Apply(changes, hashes, backup);
        return backup;
    }

    public static string? Import(string zip, IReadOnlyList<Config> selected, Catalog catalog, string backupDir)
    {
        var wanted = selected.ToDictionary(f => (f.App, f.Key));
        if (wanted.Count == 0) throw new InvalidDataException("Выберите файлы для импорта.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var changes = new List<Change>();
        try
        {
            Visit(zip, (item, bytes) =>
            {
                if (!wanted.Remove((item.App, item.Key), out var choice)) return;
                if (choice.ArchiveHash is null || !Same(choice.ArchiveHash, item.Sha256))
                    throw new InvalidDataException("Содержимое архива изменилось. Откройте его снова.");
                var file = catalog.Resolve(item.App, item.Key);
                if (file is null || !Path.IsPathFullyQualified(file.Path) || !Same(file.Path, choice.Path)
                    || Same(file.Path, Path.GetFullPath(zip)) || !paths.Add(file.Path))
                    throw new InvalidDataException($"Нет однозначного пути для {item.Key}.");
                var folder = Path.GetDirectoryName(file.Path)!;
                Directory.CreateDirectory(folder);
                var staged = Path.Combine(folder, Path.GetRandomFileName());
                using var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write);
                changes.Add(new Change(file, staged, File.Exists(file.Path) ? staged + ".old" : null));
                output.Write(bytes);
                output.Flush(true);
            });
            if (wanted.Count != 0) throw new InvalidDataException("Состав архива изменился.");

            var existing = changes.Where(c => c.Original != null).Select(c => c.File).ToList();
            string? backup = null;
            Dictionary<string, string> hashes = [];
            if (existing.Count > 0)
            {
                backup = BackupPath(backupDir);
                hashes = Save(backup, existing, false);
            }
            Apply(changes, hashes, backup);
            return backup;
        }
        finally
        {
            foreach (var change in changes)
                if (change.Staged != null) DeleteTemporary(change.Staged);
        }
    }

    // Each replacement keeps a same-volume undo file until the whole batch succeeds.
    static void Apply(List<Change> changes, Dictionary<string, string> hashes, string? backup)
    {
        int applied = 0;
        try
        {
            foreach (var change in changes)
            {
                var path = change.File.Path;
                if (change.Original == null)
                    File.Move(change.Staged!, path);
                else
                {
                    if (Hash(ReadLocal(path)) != hashes[path])
                        throw new IOException($"Файл изменился во время импорта: {path}");
                    if (change.Staged == null) File.Move(path, change.Original);
                    else File.Replace(change.Staged, path, change.Original);
                }
                applied++;
            }
        }
        catch (Exception ex)
        {
            List<string> failures = [];
            for (int i = applied - 1; i >= 0; i--)
            {
                var change = changes[i];
                try
                {
                    if (change.Original == null) File.Delete(change.File.Path);
                    else File.Move(change.Original, change.File.Path, change.Staged != null);
                }
                catch (Exception) { failures.Add(change.File.Path); }
            }
            if (failures.Count > 0)
                throw new IOException($"Не удалось отменить изменения: {string.Join(", ", failures)}. Копия: {backup}", ex);
            throw;
        }
        foreach (var change in changes)
            if (change.Original != null) DeleteTemporary(change.Original);
    }
}
