using System.Windows;
using CfgBox.Windows.Models;
using CfgBox.Windows.Services;
using CfgBox.Windows.Services.Interfaces;
using CfgBox.Windows.ViewModels;
using CfgBox.Windows.Views;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CfgBox.Windows;

public partial class App : Application
{
    private readonly IHost _host = CreateHost();

    private static IHost CreateHost()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory
        });

        var paths = builder.Configuration.GetRequiredSection(nameof(ConfigPaths)).Get<ConfigPaths>()
            ?? throw new InvalidOperationException("Не заданы пути конфигураций приложений.");
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton<IAppConfigStore, JsonAppConfigStore>();
        builder.Services.AddSingleton<IAppConfigService, AppConfigService>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        return builder.Build();
    }

    protected override async void OnStartup(
        StartupEventArgs e)
    {
        base.OnStartup(e);
        await _host.StartAsync();
        await _host.Services.GetRequiredService<IAppConfigService>().InitializeAsync();
        MainWindow = _host.Services.GetRequiredService<MainWindow>();
        MainWindow.Show();
    }

    protected override void OnExit(
        ExitEventArgs e)
    {
        try
        {
            _host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }
        finally
        {
            _host.Dispose();
            base.OnExit(e);
        }
    }
}
