using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using CfgBox.Windows.Models;
using CfgBox.Windows.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace CfgBox.Windows.Services;

public sealed class JsonAppConfigStore(
    ConfigPaths paths,
    ILogger<JsonAppConfigStore> logger) : IAppConfigStore
{
    private readonly string _root = Path.GetFullPath(paths.RootFolder, AppContext.BaseDirectory);

    private static readonly JsonSerializerOptions Options = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic)
    };

    public async Task<IReadOnlyDictionary<string, AppConfigsInfo>> LoadAllAsync(
        CancellationToken cancellationToken)
    {
        var apps = new Dictionary<string, AppConfigsInfo>(StringComparer.OrdinalIgnoreCase);
        var folders = await Task.Run(() => Directory.Exists(_root)
            ? Directory.GetDirectories(_root) : Array.Empty<string>(), cancellationToken).ConfigureAwait(false);

        foreach (var folder in folders.Order(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = Path.GetFileName(folder);
            try
            {
                apps.Add(key, await LoadAsync(key, cancellationToken).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                logger.LogWarning(ex, "Не удалось загрузить приложение из {Folder}", folder);
            }
        }

        return apps;
    }

    public async Task<AppConfigsInfo> LoadAsync(
        string key,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var folder = GetFolder(key);
        var general = await ReadAsync<GeneralInfo>(Path.Combine(folder, paths.GeneralFile), cancellationToken)
            .ConfigureAwait(false);
        var savedFolder = Path.Combine(folder, paths.SavedConfigsFolder);
        if (!Directory.Exists(savedFolder))
            return new AppConfigsInfo(general, []);

        var profiles = new List<SavedConfig>();
        foreach (var path in Directory.GetFiles(savedFolder, paths.ProfilePattern).Order(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var profile = await ReadAsync<SavedConfig>(path, cancellationToken).ConfigureAwait(false);
                if (profile.IsManual ? profile.Fields is null : profile.Values is null)
                    throw new JsonException("В профиле отсутствуют поля или значения.");

                profiles.Add(profile);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                logger.LogWarning(ex, "Пропущен профиль {Path}", path);
            }
        }

        return new AppConfigsInfo(general, profiles.OrderByDescending(item => item.IsManual).ToArray());
    }

    public async Task SaveGeneralInfoAsync(
        string key,
        GeneralInfo info,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(GetFolder(key), paths.GeneralFile);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.Asynchronous))
            {
                await JsonSerializer.SerializeAsync(stream, info, Options, cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch
        {
            File.Delete(temporaryPath);
            throw;
        }
    }

    private string GetFolder(
        string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key is "." or ".." || key.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Некорректное имя папки приложения.", nameof(key));

        return Path.Combine(_root, key);
    }

    private static async Task<T> ReadAsync<T>(
        string path,
        CancellationToken cancellationToken) where T : class
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            4096, FileOptions.Asynchronous);
        return await JsonSerializer.DeserializeAsync<T>(stream, Options, cancellationToken).ConfigureAwait(false)
            ?? throw new JsonException(path);
    }
}
