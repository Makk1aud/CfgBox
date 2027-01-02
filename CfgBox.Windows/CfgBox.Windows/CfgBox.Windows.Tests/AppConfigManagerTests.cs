using CfgBox.Windows.Models;
using CfgBox.Windows.Services;
using CfgBox.Windows.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CfgBox.Windows.Tests;

public sealed class AppConfigManagerTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();
    private static readonly ConfigPaths Paths = new("Apps", "info.json", "Profiles", "*.profile.json");

    public void Dispose() => _root.Delete(true);

    private async Task<AppConfigManager> OpenManagerAsync()
    {
        var store = new JsonAppConfigStore(Paths with { RootFolder = _root.FullName },
            NullLogger<JsonAppConfigStore>.Instance);
        var service = new AppConfigService(store);
        await service.InitializeAsync();
        return Assert.Single(service.Applications);
    }

    private DirectoryInfo CreateApp()
    {
        var app = _root.CreateSubdirectory("GameFolder");
        File.WriteAllText(Path.Combine(app.FullName, Paths.GeneralFile),
            """{"Id":"game","Name":"Game","Version":1,"Locations":[]}""");
        return app;
    }

    [Fact]
    public async Task OfflinePackageContainsOneManualCs2Profile()
    {
        var configuration = new ConfigurationBuilder().AddJsonFile("appsettings.json").Build();
        var paths = configuration.GetRequiredSection(nameof(ConfigPaths)).Get<ConfigPaths>()!;
        Assert.Equal("generalInfo.json", paths.GeneralFile);
        var service = new AppConfigService(new JsonAppConfigStore(paths, NullLogger<JsonAppConfigStore>.Instance));
        await service.InitializeAsync();
        var vm = new MainViewModel(service);

        var app = Assert.Single(vm.Applications, item => item.Id == "cs2");
        Assert.Equal("Counter-Strike 2", app.AppName);
        Assert.True(app.HasSavedConfigs);
        Assert.Contains(app.Configs.SelectMany(item => item.Files), file => file.Path == "autoexec.cfg");
        var profile = Assert.Single(app.SavedConfigs);
        Assert.True(profile.IsManual);
        Assert.Equal("Ручная настройка", profile.Name);
        Assert.Null(profile.Values);
        var field = Assert.Single(profile.Fields!, item => item.Key == "setting.cl_particle_fallback_base");
        Assert.Equal(3m, field.Max);
        Assert.Equal("Без упрощения", field.Options![0].Name);
    }

    [Fact]
    public async Task JsonStoreSkipsBrokenApplicationsAndProfiles()
    {
        var app = CreateApp();
        _root.CreateSubdirectory("Broken");
        var profiles = app.CreateSubdirectory(Paths.SavedConfigsFolder);
        File.WriteAllText(Path.Combine(profiles.FullName, "a.profile.json"),
            """{"Id":"a","Name":"Preset","ConfigFileId":"video","IsManual":false,"Values":{"x":2}}""");
        File.WriteAllText(Path.Combine(profiles.FullName, "z.profile.json"),
            """{"Id":"z","Name":"Custom","ConfigFileId":"video","IsManual":true,"Fields":[]}""");
        File.WriteAllText(Path.Combine(profiles.FullName, "empty.profile.json"), "");

        var manager = await OpenManagerAsync();
        Assert.Equal(2, manager.SavedConfigs.Count);
        Assert.Same(manager.ManualConfig, manager.SavedConfigs[0]);
        Assert.Equal("z", manager.ManualConfig!.Id);
        Assert.Equal(2, manager.SavedConfigs[1].Values!["x"].GetInt32());

        Assert.Equal("Game", manager.AppName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingOrEmptyFolderHasNoSavedConfigs(
        bool exists)
    {
        var app = CreateApp();
        if (exists)
            app.CreateSubdirectory(Paths.SavedConfigsFolder);

        var manager = await OpenManagerAsync();
        Assert.Equal("game", manager.Id);
        Assert.Equal("Game", manager.AppName);
        Assert.False(manager.HasSavedConfigs);
        Assert.Empty(manager.SavedConfigs);
    }

    [Fact]
    public async Task FolderAndFileChangesSurviveReload()
    {
        var app = CreateApp();
        var manager = await OpenManagerAsync();
        await manager.AddConfigFolderAsync(new ConfigLocation("Steam", "cfg", []));
        await manager.UpdateAppConfigsAsync();
        Assert.Equal("cfg", Assert.Single(manager.Configs).Directory);
        await manager.AddConfigFileAsync("Steam", "cfg", new ConfigFile("video", "Video", "video.txt", "KeyValues"));
        await manager.UpdateAppConfigsAsync();
        var location = Assert.Single(manager.Configs);
        Assert.Equal("video", Assert.Single(location.Files).Id);
        await manager.RemoveConfigFileAsync("Steam", "cfg", "video");
        await manager.UpdateAppConfigsAsync();
        Assert.Empty(Assert.Single(manager.Configs).Files);
    }

    [Fact]
    public async Task SingleFileCreatesLocationAndPersistsAcrossInstances()
    {
        var app = CreateApp();
        var manager = await OpenManagerAsync();
        var file = new ConfigFile("video", "Видео", "video.txt", "KeyValues");
        await manager.AddConfigFileAsync("Steam", "cfg", file);
        await manager.AddConfigFileAsync("Steam", "cfg", file);

        var reopened = await OpenManagerAsync();
        var location = Assert.Single(reopened.Configs);
        Assert.Equal(file, Assert.Single(location.Files));
        Assert.Equal("Game", reopened.AppName);
    }

    [Fact]
    public async Task FailedReplacementLeavesOriginalFileAndManagerUnchanged()
    {
        var app = CreateApp();
        var manager = await OpenManagerAsync();
        var path = Path.Combine(app.FullName, Paths.GeneralFile);
        var original = File.ReadAllText(path);
        using var locked = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var error = await Record.ExceptionAsync(() => manager.AddConfigFolderAsync(new ConfigLocation("Steam", "cfg", [])));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Empty(manager.Configs);
        Assert.Equal(original, File.ReadAllText(path));
        Assert.Empty(app.GetFiles("*.tmp"));
    }

    [Fact]
    public async Task SavedProfilesChangeOnlyAfterExplicitReload()
    {
        var app = CreateApp();
        var manager = await OpenManagerAsync();

        var profiles = app.CreateSubdirectory(Paths.SavedConfigsFolder);
        var file = Path.Combine(profiles.FullName, "saved.profile.json");
        File.WriteAllText(file, """{"Id":"a","Name":"Preset","ConfigFileId":"video","IsManual":false,"Values":{}}""");
        Assert.False(manager.HasSavedConfigs);
        await manager.UpdateAppConfigsAsync();
        Assert.True(manager.HasSavedConfigs);
        Assert.Empty(manager.Configs);

        File.Move(file, Path.Combine(profiles.FullName, "ignored.json"));
        File.WriteAllText(file, "invalid");
        await manager.UpdateAppConfigsAsync();
        Assert.False(manager.HasSavedConfigs);
    }
}
