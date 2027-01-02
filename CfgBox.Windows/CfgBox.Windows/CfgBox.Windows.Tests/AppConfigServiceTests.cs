using CfgBox.Windows.Models;
using CfgBox.Windows.Services;
using CfgBox.Windows.Services.Interfaces;
using CfgBox.Windows.ViewModels;
using Moq;
using Xunit;

namespace CfgBox.Windows.Tests;

public sealed class AppConfigServiceTests
{
    private readonly Mock<IAppConfigStore> _store = new(MockBehavior.Strict);

    [Fact]
    public async Task ConcurrentInitializationSharesManagersAcrossViewModels()
    {
        var data = new AppConfigsInfo(new GeneralInfo
        {
            Id = "game", Name = "Game", Version = 1, Locations = []
        }, []);
        var pending = new TaskCompletionSource<IReadOnlyDictionary<string, AppConfigsInfo>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _store.Setup(s => s.LoadAllAsync(default)).Returns(pending.Task);
        _store.Setup(s => s.LoadAsync("42", default)).ReturnsAsync(data);
        IAppConfigService service = new AppConfigService(_store.Object);

        var first = service.InitializeAsync();
        var second = service.InitializeAsync();
        Assert.Empty(service.Applications);
        Assert.False(second.IsCompleted);
        pending.SetResult(new Dictionary<string, AppConfigsInfo> { ["42"] = data });
        await Task.WhenAll(first, second);

        var manager = Assert.Single(new MainViewModel(service).Applications);
        await service.InitializeAsync();
        Assert.Same(manager, Assert.Single(new MainViewModel(service).Applications));
        await manager.UpdateAppConfigsAsync();
        _store.Verify(s => s.LoadAllAsync(default), Times.Once);
        _store.Verify(s => s.LoadAsync("42", default), Times.Once);
    }

    [Fact]
    public async Task FailedInitializationCanRetryAndEmptyResultIsCached()
    {
        _store.SetupSequence(s => s.LoadAllAsync(default))
            .ThrowsAsync(new IOException())
            .ReturnsAsync(new Dictionary<string, AppConfigsInfo>());
        var service = new AppConfigService(_store.Object);

        await Assert.ThrowsAsync<IOException>(() => service.InitializeAsync());
        await service.InitializeAsync();
        await service.InitializeAsync();

        Assert.Empty(service.Applications);
        _store.Verify(s => s.LoadAllAsync(default), Times.Exactly(2));
    }
}
