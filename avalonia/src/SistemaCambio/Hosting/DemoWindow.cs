using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SistemaCambio.Hosting;

/// <summary>
/// Reemplazo de <see cref="Window"/> para el target WebAssembly.
/// El navegador no tiene ventanas nativas (Avalonia corre en un único canvas), así que cada
/// "ventana" de la app original es un control que <see cref="WindowHost"/> muestra como panel
/// modal flotante. Mantiene la API que usan las vistas (Title, Show, ShowDialog, Close, Closed,
/// Owner, StorageProvider), de modo que los XAML y code-behind originales casi no cambian.
/// </summary>
public class DemoWindow : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<DemoWindow, string?>(nameof(Title), "");

    public static readonly StyledProperty<bool> CanResizeProperty =
        AvaloniaProperty.Register<DemoWindow, bool>(nameof(CanResize), true);

    public static readonly StyledProperty<SizeToContent> SizeToContentProperty =
        AvaloniaProperty.Register<DemoWindow, SizeToContent>(nameof(SizeToContent), SizeToContent.Manual);

    public static readonly StyledProperty<WindowStartupLocation> WindowStartupLocationProperty =
        AvaloniaProperty.Register<DemoWindow, WindowStartupLocation>(nameof(WindowStartupLocation));

    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public bool CanResize { get => GetValue(CanResizeProperty); set => SetValue(CanResizeProperty, value); }
    public SizeToContent SizeToContent { get => GetValue(SizeToContentProperty); set => SetValue(SizeToContentProperty, value); }
    public WindowStartupLocation WindowStartupLocation { get => GetValue(WindowStartupLocationProperty); set => SetValue(WindowStartupLocationProperty, value); }

    public DemoWindow? Owner { get; internal set; }

    public event EventHandler? Opened;
    public event EventHandler? Closed;

    private TaskCompletionSource? _cierre;
    internal bool EstaAbierta { get; set; }

    public DemoWindow() => Focusable = true;

    protected override Type StyleKeyOverride => typeof(ContentControl);

    public IStorageProvider StorageProvider =>
        TopLevel.GetTopLevel(this)?.StorageProvider
        ?? throw new InvalidOperationException("La ventana todavía no está en pantalla.");

    /// <summary>Muestra la ventana como panel flotante.</summary>
    public void Show() => WindowHost.Current.Abrir(this);

    /// <summary>Muestra la ventana como modal y devuelve una tarea que termina al cerrarla.</summary>
    public Task ShowDialog(DemoWindow owner)
    {
        Owner = owner;
        _cierre = new TaskCompletionSource();
        WindowHost.Current.Abrir(this);
        return _cierre.Task;
    }

    public void Close() => WindowHost.Current.Cerrar(this);

    internal void NotificarAbierta() => Opened?.Invoke(this, EventArgs.Empty);

    internal void NotificarCerrada()
    {
        Closed?.Invoke(this, EventArgs.Empty);
        _cierre?.TrySetResult();
    }
}
