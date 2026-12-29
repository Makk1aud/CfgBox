using System.IO;
using System.IO.Compression;
using System.Text.Json;
using static CfgBox.ArchiveFormat;

namespace CfgBox;

internal static class ArchiveWriter
{
    internal static string BackupPath(string directory, IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
        storage.CreateDirectory(directory);
        return Path.Combine(directory, $"CfgBox_{DateTime.Now:yyyy-MM-dd_HH-mm-ss_fff}_{Guid.NewGuid():N}.zip");
    }

    internal static Dictionary<string, string> Save(string zip, IReadOnlyList<Config> files, bool overwrite,
        IArchiveFiles? storage = null)
    {
        storage ??= DiskArchiveFiles.Instance;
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
            using (var output = storage.CreateNew(temp))
            {
                created = true;
                hashes = WriteArchive(output, target, files, storage);
                storage.FlushToDisk(output);
            }
            Visit(temp, storage: storage);
            storage.Move(temp, target, overwrite);
            created = false;
            return hashes;
        }
        finally { if (created) FileTransaction.DeleteTemporary(temp, storage); }
    }

    static Dictionary<string, string> WriteArchive(Stream output, string target, IReadOnlyList<Config> files,
        IArchiveFiles storage)
    {
        using var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var manifest = new Manifest(1, []);
        var budget = new SizeBudget();
        foreach (var file in files)
        {
            if (Same(Path.GetFullPath(file.Path), target) || hashes.ContainsKey(file.Path))
                throw new InvalidDataException("Совпадение путей файлов.");

            using var input = storage.OpenRead(file.Path);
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
}
