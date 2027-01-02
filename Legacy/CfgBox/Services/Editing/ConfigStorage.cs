using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CfgBox;

internal interface IConfigStorage
{
    string Read(string path);
    bool IsReadOnly(string path);
    string Save(Config file, string original, string edited, string backupDir, bool allowReadOnly);
}

internal sealed class ConfigStorage : IConfigStorage
{
    static readonly UTF8Encoding Utf8 = new(false, true);

    public string Read(string path)
    {
        if (!DiscoveryPaths.PlainPath(path)) throw new IOException("Недоступный путь к настройкам.");
        using var input = System.IO.File.OpenRead(path);
        if (input.Length > 4 * 1024 * 1024) throw new InvalidDataException("Файл слишком большой для редактора.");
        var data = new byte[input.Length];
        input.ReadExactly(data);
        return Utf8.GetString(data);
    }

    public bool IsReadOnly(string path) => new FileInfo(path).IsReadOnly;

    public string Save(Config file, string text, string edited, string backupDir, bool allowReadOnly)
    {
        if (Read(file.Path) != text) throw Changed();

        if (IsReadOnly(file.Path) && !allowReadOnly) throw ApprovalRequired();

        var backup = ArchiveWriter.BackupPath(backupDir);
        var hashes = ArchiveWriter.Save(backup, [file], overwrite: false);
        if (hashes[file.Path] != Hash(Utf8.GetBytes(text))) throw Changed();

        Replace(file, Utf8.GetBytes(edited), backup, hashes, allowReadOnly);
        return backup;
    }

    void Replace(Config file, byte[] bytes, string backup, Dictionary<string, string> hashes, bool allowReadOnly)
    {
        List<FileTransaction.Change> changes = [];
        try
        {
            if (!DiscoveryPaths.PlainPath(file.Path)) throw Changed();
            using (var output = FileTransaction.StageFile(file, Hash(bytes), changes))
            {
                if (changes[0].Original == null) throw Changed();
                output.Write(bytes);
                DiskArchiveFiles.Instance.FlushToDisk(output);
            }
            ApplyChanges(file, changes, hashes, backup, allowReadOnly);
        }
        finally
        {
            foreach (var change in changes)
                if (change.Staged != null) FileTransaction.DeleteTemporary(change.Staged);
        }
    }

    void ApplyChanges(Config file, List<FileTransaction.Change> changes, Dictionary<string, string> hashes,
        string backup, bool allowReadOnly)
    {
        if (!DiscoveryPaths.PlainPath(file.Path)) throw Changed();
        if (!IsReadOnly(file.Path))
        {
            FileTransaction.Apply(changes, hashes, backup);
            return;
        }

        if (!allowReadOnly) throw ApprovalRequired();
        new FileInfo(file.Path).IsReadOnly = false;
        try
        {
            FileTransaction.Apply(changes, hashes, backup);
        }
        finally
        {
            // Replacement creates a new file at the same path.
            if (!DiscoveryPaths.PlainPath(file.Path)) throw Changed();
            new FileInfo(file.Path).IsReadOnly = true;
        }
    }

    static UnauthorizedAccessException ApprovalRequired() =>
        new("Файл доступен только для чтения. Нажмите «Сохранить» ещё раз и подтвердите изменение.");

    static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    static IOException Changed() => new("Файл изменился после открытия. Откройте настройки заново.");
}
