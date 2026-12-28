using System.IO;

namespace CfgBox;

public sealed class ImportPlan
{
    readonly Dictionary<string, Destination> destinations;
    int started;

    internal ImportPlan(string zip, Config[] files, string warning)
    {
        Zip = zip;
        Files = Array.AsReadOnly(files);
        CustomFiles = Array.AsReadOnly(files.Where(f => f.IsCustom).ToArray());
        RunningWarning = warning;
        destinations = files.ToDictionary(f => f.Path, f => Inspect(f.Path), StringComparer.OrdinalIgnoreCase);
        ReplacementCount = destinations.Values.Count(d => d.Exists);
    }

    internal string Zip { get; }
    public IReadOnlyList<Config> Files { get; }
    public IReadOnlyList<Config> CustomFiles { get; }
    public int ReplacementCount { get; }
    public string RunningWarning { get; }

    internal void Begin()
    {
        if (Interlocked.Exchange(ref started, 1) != 0)
            throw new InvalidDataException("План импорта уже использован. Подтвердите импорт ещё раз.");
        CheckDestinations();
    }

    internal void CheckDestinations()
    {
        foreach (var (path, expected) in destinations)
            if (Inspect(path) != expected)
                throw new IOException($"Назначение изменилось после проверки: {path}");
    }

    readonly record struct Destination(bool Exists, long Length, DateTime ModifiedUtc);

    static Destination Inspect(string path)
    {
        var file = new FileInfo(path);
        if (Directory.Exists(path))
            throw new IOException($"Вместо файла найдена папка: {path}");
        return file.Exists ? new(true, file.Length, file.LastWriteTimeUtc) : default;
    }
}
