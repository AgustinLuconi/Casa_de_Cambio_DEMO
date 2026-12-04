using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using SistemaCambio.ApiClient;
using SistemaCambio.Demo;
using SistemaCambio.Hosting;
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

        // En el navegador no hay ventanas nativas: toda la app vive en una vista única
        // (WindowHost) que muestra el login, la ventana principal y los paneles modales.
        if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            single.MainView = new WindowHost();
            MostrarLogin();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Muestra el login; al ingresar con éxito pasa a la ventana principal.</summary>
    public static void MostrarLogin()
    {
        Services.GetRequiredService<DemoStore>().Reset();
        Services.GetRequiredService<AuthTokenStore>().Clear();

        var login = new LoginWindow();
        login.Closed += (_, _) =>
        {
            if (!login.LoginExitoso) { MostrarLogin(); return; }
            var apiClient = Services.GetRequiredService<ICasaCambioApiClient>();
            var main = new MainWindow { DataContext = new MainWindowViewModel(apiClient) };
            WindowHost.Current.MostrarRaiz(main, ocuparTodo: true);
        };
        WindowHost.Current.MostrarRaiz(login, ocuparTodo: false);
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
