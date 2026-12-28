using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CfgBox;

internal static class SettingsLoader
{
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Config");
    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    static readonly Lazy<PathSettings> PathsFile = new(LoadPaths);
    internal static PathSettings Paths => PathsFile.Value;
    internal static string BackupDirectory => Path.GetFullPath(Paths.BackupDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    internal static T Read<T>(string file) => ReadFile<T>(Path.Combine(Folder, file));

    static T ReadFile<T>(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, Options) ?? throw new JsonException("Пустой файл.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Ошибка в {path}\n{ex.Message}", ex);
        }
    }

    static PathSettings LoadPaths()
    {
        var settings = Read<PathSettings>("paths.json");
        if (!HasValidPaths(settings))
            throw new InvalidDataException("Проверьте пути и ключи реестра в Config/paths.json.");
        return settings;
    }

    static bool HasValidPaths(PathSettings settings)
    {
        var steam = settings.Steam;
        return Catalog.SafeRelative(settings.CustomFiles)
            && Catalog.SafeRelative(settings.BackupDirectory)
            && Catalog.SafeRelative(steam.Fallback)
            && Catalog.SafeRelative(steam.Libraries)
            && steam.Registry.All(HasRegistryKey);
    }

    static bool HasRegistryKey(RegistryLocation? location) =>
        !string.IsNullOrWhiteSpace(location?.Key);

    internal static Dictionary<string, AppDefinition> LoadApps(string? directory = null)
    {
        var apps = new Dictionary<string, AppDefinition>(StringComparer.OrdinalIgnoreCase);
        var folder = directory ?? Path.Combine(Folder, "Apps");
        foreach (var path in Directory.EnumerateFiles(folder, "*.json").Order())
        {
            var app = ReadFile<AppDefinition>(path);
            DefinitionValidator.Validate(app, path);
            if (!apps.TryAdd(app.Name, app))
                throw new InvalidDataException($"Приложение «{app.Name}» уже описано. Проверьте {path}.");
        }

        if (apps.Count == 0) throw new InvalidDataException($"В {folder} нет описаний приложений.");
        return apps;
    }
}
