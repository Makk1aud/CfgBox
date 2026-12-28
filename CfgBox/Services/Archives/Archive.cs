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
    const long ModLimit = 2L * 1024 * 1024 * 1024;
    const long ArchiveLimit = 8L * 1024 * 1024 * 1024;

    internal static bool IsMod(string app, string key) =>
        app == "Deadlock" && FilePattern.IsMod(key);

    sealed class SizeBudget
    {
        long total;
        long ordinary;

        public void Add(string app, string key, long size)
        {
            if (size < 0) throw new InvalidDataException("Некорректный размер файла.");
            if (IsMod(app, key))
            {
                if (size > ModLimit)
                    throw new InvalidDataException("Размер мода Deadlock превышает 2 ГиБ.");
            }
            else
            {
                if (size > FileLimit || size > TotalLimit - ordinary)
                    throw new InvalidDataException("Для обычных файлов допустимо 64 МиБ на файл и 512 МиБ суммарно.");
                ordinary += size;
            }
            if (size > ArchiveLimit - total)
                throw new InvalidDataException("Общий размер файлов превышает 8 ГиБ.");
            total += size;
        }
    }

    // Hash only the declared payload and refuse extra bytes before they reach disk.
    static string CopyAndHash(Stream input, Stream output, long size)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> buffer = stackalloc byte[16384];
        while (size > 0)
        {
            var chunk = buffer[..(int)Math.Min(size, buffer.Length)];
            input.ReadExactly(chunk);
            hash.AppendData(chunk);
            output.Write(chunk);
            size -= chunk.Length;
        }
        if (input.ReadByte() != -1) throw new InvalidDataException("Превышен размер файла.");
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    static bool IsValidEntryName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (name.Length > 255) return false;
        if (name.EndsWith('.') || name.EndsWith(' ')) return false;
        return name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    static void CheckName(string name)
    {
        if (!IsValidEntryName(name))
            throw new InvalidDataException("Недопустимое имя в архиве.");
    }

    static bool IsSha256(string? digest) =>
        digest is { Length: 64 } && digest.All(char.IsAsciiHexDigit);

    static void CheckItem(Item? item)
    {
        if (item?.Key is not { Length: <= 1024 } || !IsSha256(item.Sha256))
            throw new InvalidDataException("Повреждено описание файла в архиве.");

        CheckName(item.App);
        foreach (var part in item.Key.Split('/')) CheckName(part);
    }

    static List<Item> CheckManifest(Manifest? manifest)
    {
        if (manifest is not { Version: 1, Files.Count: > 0 and <= CountLimit })
            throw new InvalidDataException("Нужен архив CfgBox версии 1 с файлами настроек.");

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var budget = new SizeBudget();
        foreach (var item in manifest.Files)
        {
            CheckItem(item);
            if (!seen.Add(item.App + "/" + item.Key))
                throw new InvalidDataException("В архиве есть дубликаты настроек.");
            budget.Add(item.App, item.Key, item.Size);
        }
        return manifest.Files;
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
        var files = CheckManifest(manifest);
        if (archive.Entries.Count != files.Count + 1)
            throw new InvalidDataException("Состав архива не соответствует манифесту.");
        for (int i = 0; i < files.Count; i++)
            if (archive.GetEntry(EntryName(i))?.Length != files[i].Size)
                throw new InvalidDataException("Состав архива не соответствует манифесту.");
        return files;
    }

    static void Visit(string zip, Func<Item, FileStream?>? stage = null, Action<Item>? verified = null)
    {
        using var archive = ZipFile.OpenRead(zip);
        var files = ReadIndex(archive);
        for (int i = 0; i < files.Count; i++)
        {
            var item = files[i];
            var entry = archive.GetEntry(EntryName(i))
                ?? throw new InvalidDataException("В архиве отсутствует файл.");
            using var input = entry.Open();
            using var output = stage?.Invoke(item);
            var digest = CopyAndHash(input, output ?? Stream.Null, item.Size);
            if (!Same(digest, item.Sha256))
                throw new InvalidDataException($"Файл повреждён: {item.Key}");
            output?.Flush(true);
            verified?.Invoke(item);
        }
    }

    static Config DescribeItem(Item item, Catalog catalog)
    {
        var local = catalog.Resolve(item.App, item.Key);
        return new Config(item.App, item.Key, local?.Label ?? item.Key, local?.Path ?? "", item.Size);
    }

    // Only fully verified previews carry the hash required for import.
    internal static List<Config> Describe(string zip, Catalog catalog)
    {
        using var archive = ZipFile.OpenRead(zip);
        return ReadIndex(archive).Select(item => DescribeItem(item, catalog)).ToList();
    }

    public static List<Config> Read(string zip, Catalog catalog)
    {
        var result = new List<Config>();
        Visit(zip, verified: item => result.Add(DescribeItem(item, catalog) with { ArchiveHash = item.Sha256 }));
        return result;
    }

    static string HashLocal(Config file)
    {
        using var input = File.OpenRead(file.Path);
        var size = input.Length;
        new SizeBudget().Add(file.App, file.Key, size);
        return CopyAndHash(input, Stream.Null, size);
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
        Dictionary<string, string> hashes;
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
                hashes = WriteArchive(output, target, files);
                output.Flush(true);
            }
            Visit(temp);
            File.Move(temp, target, overwrite);
            created = false;
            return hashes;
        }
        finally { if (created) DeleteTemporary(temp); }
    }

    static Dictionary<string, string> WriteArchive(Stream output, string target, IReadOnlyList<Config> files)
    {
        using var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var manifest = new Manifest(1, []);
        var budget = new SizeBudget();
        foreach (var file in files)
        {
            if (Same(Path.GetFullPath(file.Path), target) || hashes.ContainsKey(file.Path))
                throw new InvalidDataException("Совпадение путей файлов.");

            using var input = File.OpenRead(file.Path);
            var size = input.Length;
            budget.Add(file.App, file.Key, size);
            var compression = IsMod(file.App, file.Key) ? CompressionLevel.Fastest : CompressionLevel.Optimal;
            using var stream = archive.CreateEntry(EntryName(manifest.Files.Count), compression).Open();
            var digest = CopyAndHash(input, stream, size);
            hashes.Add(file.Path, digest);
            manifest.Files.Add(new Item(file.App, file.Key, size, digest));
        }

        CheckManifest(manifest);
        using var header = archive.CreateEntry("manifest.json").Open();
        JsonSerializer.Serialize(header, manifest);
        return hashes;
    }

    // Staged is absent on deletion. Original is absent when creating a new file.
    record Change(Config File, string? Staged, string? Original);

    static string BackupPath(string directory)
    {
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, $"CfgBox_{DateTime.Now:yyyy-MM-dd_HH-mm-ss_fff}_{Guid.NewGuid():N}.zip");
    }

    public static string DeleteSettings(string app, IReadOnlyList<Config> confirmed, Catalog catalog, string backupDir,
        IReadOnlyList<Config>? preview = null)
    {
        var files = catalog.Scan().Where(f => f.App == app && !f.IsCustom).ToList();
        if (files.Count == 0 || !files.SequenceEqual(confirmed))
            throw new InvalidDataException("Список настроек изменился. Обновите список и проверьте файлы ещё раз.");

        return DeleteWithBackup(files, backupDir, catalog, preview);
    }

    public static string DeleteConfig(Config confirmed, Catalog catalog, string backupDir,
        IReadOnlyList<Config>? preview = null)
    {
        var file = catalog.Scan().FirstOrDefault(f => !f.IsCustom && f == confirmed)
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
        var hashes = Save(backup, files, overwrite: false);
        Apply(changes, hashes, backup);
        return backup;
    }

    public static string? Import(string zip, IReadOnlyList<Config> selected, Catalog catalog, string backupDir)
    {
        var changes = new List<Change>();
        try
        {
            StageImport(zip, selected, catalog, changes);
            return ApplyWithBackup(changes, backupDir);
        }
        finally
        {
            foreach (var change in changes)
                if (change.Staged != null) DeleteTemporary(change.Staged);
        }
    }

    static void StageImport(string zip, IReadOnlyList<Config> selected, Catalog catalog, List<Change> changes)
    {
        var wanted = selected.ToDictionary(f => (f.App, f.Key));
        if (wanted.Count == 0) throw new InvalidDataException("Выберите файлы для импорта.");

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Visit(zip, stage: item =>
        {
            if (!wanted.Remove((item.App, item.Key), out var choice)) return null;
            if (choice.ArchiveHash is null || !Same(choice.ArchiveHash, item.Sha256))
                throw new InvalidDataException("Содержимое архива изменилось. Откройте его снова.");

            var file = ResolveDestination(catalog, choice, zip, paths);
            return StageFile(file, changes);
        });
        if (wanted.Count != 0) throw new InvalidDataException("Состав архива изменился.");
    }

    static bool MatchesSelectedPath(string resolved, string selected) =>
        Path.IsPathFullyQualified(resolved) && Same(resolved, selected);

    static Config ResolveDestination(Catalog catalog, Config choice, string zip, HashSet<string> paths)
    {
        var file = catalog.ResolveApproved(choice);
        var error = $"Нет однозначного пути для {choice.Key}.";
        if (file is null || !MatchesSelectedPath(file.Path, choice.Path))
            throw new InvalidDataException(error);

        if (Same(file.Path, Path.GetFullPath(zip)) || !paths.Add(file.Path))
            throw new InvalidDataException(error);

        return catalog.ForBackup(file);
    }

    static FileStream StageFile(Config file, List<Change> changes)
    {
        var folder = Path.GetDirectoryName(file.Path)!;
        Directory.CreateDirectory(folder);
        var staged = Path.Combine(folder, Path.GetRandomFileName());
        var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write);
        // Register immediately so the caller also cleans up failed writes.
        changes.Add(new Change(file, staged, File.Exists(file.Path) ? staged + ".old" : null));
        return output;
    }

    static string? ApplyWithBackup(List<Change> changes, string backupDir)
    {
        var existing = changes.Where(c => c.Original != null).Select(c => c.File).ToList();
        string? backup = null;
        Dictionary<string, string> hashes = [];
        if (existing.Count > 0)
        {
            backup = BackupPath(backupDir);
            hashes = Save(backup, existing, overwrite: false);
        }
        Apply(changes, hashes, backup);
        return backup;
    }

    // Each replacement keeps a same-volume undo file until the whole batch succeeds.
    static void Apply(List<Change> changes, Dictionary<string, string> hashes, string? backup)
    {
        int applied = 0;
        try
        {
            foreach (var change in changes)
            {
                ApplyChange(change, hashes);
                applied++;
            }
        }
        catch (Exception ex)
        {
            var failures = RollBack(changes, applied);
            if (failures.Count > 0)
                throw new IOException($"Не удалось отменить изменения: {string.Join(", ", failures)}. Копия: {backup}", ex);
            throw;
        }
        foreach (var change in changes)
            if (change.Original != null) DeleteTemporary(change.Original);
    }

    static void ApplyChange(Change change, Dictionary<string, string> hashes)
    {
        var path = change.File.Path;
        if (change.Original == null)
        {
            File.Move(change.Staged!, path);
            return;
        }

        if (HashLocal(change.File) != hashes[path])
            throw new IOException($"Файл изменился во время импорта: {path}");

        if (change.Staged == null) File.Move(path, change.Original);
        else File.Replace(change.Staged, path, change.Original);
    }

    static List<string> RollBack(List<Change> changes, int applied)
    {
        List<string> failures = [];
        for (int i = applied - 1; i >= 0; i--)
        {
            var change = changes[i];
            try
            {
                if (change.Original == null) File.Delete(change.File.Path);
                else File.Move(change.Original, change.File.Path, overwrite: change.Staged != null);
            }
            catch (Exception) { failures.Add(change.File.Path); }
        }
        return failures;
    }
}
