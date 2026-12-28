using System.IO;
using static CfgBox.ArchiveFormat;
using static CfgBox.ArchiveWriter;

namespace CfgBox;

internal static class FileTransaction
{
    // Staged is absent on deletion. Original is absent when creating a new file.
    internal record Change(Config File, string? Staged, string? Original);

    static string HashLocal(Config file)
    {
        using var input = File.OpenRead(file.Path);
        var size = input.Length;
        new SizeBudget().Add(file.App, file.Key, size);
        return CopyAndHash(input, Stream.Null, size);
    }

    internal static void DeleteTemporary(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static FileStream StageFile(Config file, List<Change> changes)
    {
        var folder = Path.GetDirectoryName(file.Path)!;
        Directory.CreateDirectory(folder);
        var staged = Path.Combine(folder, Path.GetRandomFileName());
        var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write);
        // Register immediately so the caller also cleans up failed writes.
        changes.Add(new Change(file, staged, File.Exists(file.Path) ? staged + ".old" : null));
        return output;
    }

    internal static string? ApplyWithBackup(List<Change> changes, string backupDir)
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
    internal static void Apply(List<Change> changes, Dictionary<string, string> hashes, string? backup)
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
