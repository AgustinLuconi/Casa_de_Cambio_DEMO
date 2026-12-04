using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using SistemaCambio.ApiClient;
using SistemaCambio.Demo;
using SistemaCambio.Services;
using SistemaCambio.ViewModels;
using SistemaCambio.Views;
using System.Linq;

namespace SistemaCambio;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var serviceCollection = new ServiceCollection();
        serviceCollection.ConfigurarServicios();
        Services = serviceCollection.BuildServiceProvider();

        DisableAvaloniaDataAnnotationValidation();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            MostrarLogin();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Muestra el login; al ingresar con éxito pasa a la ventana principal.</summary>
    public static void MostrarLogin()
    {
        if (Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;
        var anterior = desktop.MainWindow;
        Services.GetRequiredService<DemoStore>().Reset();
        Services.GetRequiredService<AuthTokenStore>().Clear();

        var login = new LoginWindow();
        desktop.MainWindow = login;
        login.Closed += (_, _) =>
        {
            if (!login.LoginExitoso) { desktop.Shutdown(); return; }
            var apiClient = Services.GetRequiredService<ICasaCambioApiClient>();
            var main = new MainWindow { DataContext = new MainWindowViewModel(apiClient) };
            main.Closed += (_, _) => { if (desktop.MainWindow == main) desktop.Shutdown(); };
            desktop.MainWindow = main;
            main.Show();
        };
        login.Show();
        anterior?.Close();
    }

    private static void DisableAvaloniaDataAnnotationValidation()
    {
        var dataValidationPluginsToRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();
        foreach (var plugin in dataValidationPluginsToRemove)
        {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }
}
