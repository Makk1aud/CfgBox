using System.IO;
using static CfgBox.ArchiveFormat;
using static CfgBox.ArchiveWriter;

namespace CfgBox;

internal static class FileTransaction
{
    // Staged is absent on deletion. Original is absent when creating a new file.
    internal record Change(Config File, string? Staged, string? Original, string? ImportedHash = null);

    static string HashLocal(Config file, IArchiveFiles storage)
    {
        using var input = storage.OpenRead(file.Path);
        var size = input.Length;
        new SizeBudget().Add(file.App, file.Key, size);
        return CopyAndHash(input, Stream.Null, size);
    }

    internal static void DeleteTemporary(string path, IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
        try { storage.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static Stream StageFile(Config file, string importedHash, List<Change> changes,
        IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
        var folder = Path.GetDirectoryName(file.Path)!;
        storage.CreateDirectory(folder);
        var staged = Path.Combine(folder, Path.GetRandomFileName());
        var original = storage.Exists(file.Path) ? staged + ".old" : null;
        var output = storage.CreateNew(staged);
        // Register immediately so the caller also cleans up failed writes.
        changes.Add(new Change(file, staged, original, importedHash));
        return output;
    }

    internal static string? ApplyWithBackup(List<Change> changes, string backupDir, IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
        var existing = changes.Where(c => c.Original != null).Select(c => c.File).ToList();
        string? backup = null;
        Dictionary<string, string> hashes = [];
        if (existing.Count > 0)
        {
            backup = BackupPath(backupDir, storage);
            hashes = Save(backup, existing, overwrite: false, storage);
        }
        Apply(changes, hashes, backup, storage);
        return backup;
    }

    // Each replacement keeps a same-volume undo file until the whole batch succeeds.
    internal static void Apply(List<Change> changes, Dictionary<string, string> hashes, string? backup,
        IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
        int applied = 0;
        try
        {
            foreach (var change in changes)
            {
                ApplyChange(change, hashes, storage);
                applied++;
            }
        }
        catch (Exception ex)
        {
            var failures = RollBack(changes, applied, storage);
            if (failures.Count > 0)
                throw new IOException($"Не удалось отменить изменения: {string.Join(", ", failures)}. Копия: {backup}", ex);
            throw;
        }
        foreach (var change in changes)
            if (change.Original != null) DeleteTemporary(change.Original, storage);
    }

    static void ApplyChange(Change change, Dictionary<string, string> hashes, IArchiveFiles storage)
    {
        var path = change.File.Path;
        if (change.Original == null)
        {
            storage.Move(change.Staged!, path);
            return;
        }

        if (HashLocal(change.File, storage) != hashes[path])
            throw new IOException($"Файл изменился во время импорта: {path}");

        if (change.Staged == null) storage.Move(path, change.Original);
        else storage.Replace(change.Staged, path, change.Original);
    }

    static void Undo(Change change, IArchiveFiles storage)
    {
        var path = change.File.Path;
        if (!storage.PlainPath(path))
            throw new IOException($"Путь изменился во время импорта: {path}");

        bool replace = change.ImportedHash != null && storage.Exists(path);
        if (replace && !Same(HashLocal(change.File, storage), change.ImportedHash!))
            throw new IOException($"Файл изменился после импорта: {path}");

        if (change.Original != null) storage.Move(change.Original, path, overwrite: replace);
        else if (replace) storage.Delete(path);
    }

    internal static List<string> RollBack(List<Change> changes, int applied, IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
        List<string> failures = [];
        for (int i = applied - 1; i >= 0; i--)
        {
            var change = changes[i];
            try { Undo(change, storage); }
            catch (Exception) { failures.Add(change.File.Path); }
        }
        return failures;
    }
}
