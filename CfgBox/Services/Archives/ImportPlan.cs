using System.IO;

namespace CfgBox;

public sealed class ImportPlan
{
    readonly IImportPreview preview;
    readonly Dictionary<string, Destination> destinations;
    int started;

    internal ImportPlan(string zip, Config[] files, string warning, IImportPreview preview)
    {
        this.preview = preview;
        Zip = zip;
        Files = Array.AsReadOnly(files);
        CustomFiles = Array.AsReadOnly(files.Where(f => f.IsCustom).ToArray());
        RunningWarning = warning;
        destinations = files.ToDictionary(f => f.Path, f => preview.Inspect(f.Path), StringComparer.OrdinalIgnoreCase);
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
            if (preview.Inspect(path) != expected)
                throw new IOException($"Назначение изменилось после проверки: {path}");
    }
}
