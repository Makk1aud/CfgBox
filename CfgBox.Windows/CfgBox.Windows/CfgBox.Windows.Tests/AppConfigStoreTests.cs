using CfgBox.Windows.Models;
using CfgBox.Windows.Services;
using CfgBox.Windows.Services.Interfaces;
using Moq;
using Xunit;

namespace CfgBox.Windows.Tests;

public sealed class AppConfigStoreTests
{
    private const string Key = "42";
    private readonly Mock<IAppConfigStore> _store = new(MockBehavior.Strict);
    private readonly AppConfigsInfo _data = new(new GeneralInfo
    {
        Id = "game",
        Name = "Game",
        Version = 1,
        Locations = []
    }, []);

    [Fact]
    public async Task ConcurrentAddsSerializeWritesAndPreserveBothFiles()
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _store.SetupSequence(s => s.SaveGeneralInfoAsync(Key, It.IsAny<GeneralInfo>(), default))
            .Returns(pending.Task).Returns(Task.CompletedTask);
        var manager = new AppConfigManager(Key, _data, _store.Object);
        var first = manager.AddConfigFileAsync("Steam", "cfg", new ConfigFile("a", "A", "a.txt", "Text"));
        var second = manager.AddConfigFileAsync("Steam", "cfg", new ConfigFile("b", "B", "b.txt", "Text"));

        Assert.Empty(manager.Configs);
        _store.Verify(s => s.SaveGeneralInfoAsync(Key, It.IsAny<GeneralInfo>(), default), Times.Once);
        pending.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(["a", "b"], Assert.Single(manager.Configs).Files.Select(file => file.Id));
        _store.Verify(s => s.SaveGeneralInfoAsync(Key, manager.GeneralInfo, default), Times.Once);
    }

    [Fact]
    public async Task CancelledWriteKeepsPreviousStateAndReleasesGate()
    {
        using var source = new CancellationTokenSource();
        var folder = new ConfigLocation("Steam", "cfg", []);
        var manager = new AppConfigManager(Key, _data, _store.Object);
        _store.Setup(s => s.SaveGeneralInfoAsync(Key, It.IsAny<GeneralInfo>(), source.Token))
            .Returns(() => Task.Delay(Timeout.Infinite, source.Token));
        _store.Setup(s => s.SaveGeneralInfoAsync(Key, It.IsAny<GeneralInfo>(), default))
            .Returns(Task.CompletedTask);

        var write = manager.AddConfigFolderAsync(folder, source.Token);
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => write);
        Assert.Empty(manager.Configs);

        await manager.AddConfigFolderAsync(folder).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(folder, Assert.Single(manager.Configs));
    }

    [Fact]
    public async Task UnchangedLocationsDoNotTriggerWrites()
    {
        var folder = new ConfigLocation("Steam", "cfg", []);
        var data = _data with { GeneralInfo = _data.GeneralInfo with { Locations = [folder] } };
        var manager = new AppConfigManager(Key, data, _store.Object);
        await manager.AddConfigFolderAsync(folder);
        await manager.RemoveConfigFileAsync("Steam", "cfg", "missing");
        _store.VerifyNoOtherCalls();
    }
}
