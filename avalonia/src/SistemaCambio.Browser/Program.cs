using System;
using System.Threading.Tasks;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using SistemaCambio;

[assembly: SupportedOSPlatform("browser")]

internal sealed partial class Program
{
    private static async Task Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Console.WriteLine("UNHANDLED " + e.ExceptionObject);
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) => Console.WriteLine("UNOBSERVED " + e.Exception);
        await BuildAvaloniaApp()
            .WithInterFont()
            .StartBrowserAppAsync("out");
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>();
}
