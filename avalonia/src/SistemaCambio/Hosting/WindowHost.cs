using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace SistemaCambio.Hosting;

/// <summary>
/// Raíz visual de la app en el navegador: una capa base (login o ventana principal) y encima
/// una pila de paneles modales con barra de título arrastrable, equivalentes a las ventanas
/// de escritorio de la aplicación original.
/// </summary>
public class WindowHost : Grid
{
    public static WindowHost Current { get; private set; } = null!;

    private readonly ContentControl _raiz = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly Grid _capaModales = new() { IsHitTestVisible = true };
    private readonly List<(DemoWindow Ventana, Border Marco)> _modales = new();

    public DemoWindow? VentanaRaiz { get; private set; }

    public WindowHost()
    {
        Current = this;
        Children.Add(_raiz);
        Children.Add(_capaModales);
        Focusable = true;
        // Si el foco quedó fuera de la ventana (p. ej. en el canvas), los KeyBindings no se disparan:
        // se reenvían desde el TopLevel a la ventana activa (el modal superior o la principal).
        AttachedToVisualTree += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not { } top) return;
            top.AddHandler(KeyDownEvent, (_, e) =>
            {
                if (e.Handled) return;
                var activa = _modales.Count > 0 ? _modales[^1].Ventana : VentanaRaiz;
                if (activa is null) return;
                foreach (var kb in activa.KeyBindings)
                {
                    if (kb.Gesture is { } g && g.Matches(e) && kb.Command?.CanExecute(kb.CommandParameter) == true)
                    {
                        kb.Command.Execute(kb.CommandParameter);
                        e.Handled = true;
                        return;
                    }
                }
                if (e.Key == Key.Escape && _modales.Count > 0) { activa.Close(); e.Handled = true; }
            });
        };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && !e.Handled && _modales.Count > 0)
            {
                _modales[^1].Ventana.Close();
                e.Handled = true;
            }
        };
    }

    /// <summary>Reemplaza la ventana de base (login ↔ principal) y cierra los modales abiertos.</summary>
    public void MostrarRaiz(DemoWindow ventana, bool ocuparTodo)
    {
        foreach (var m in _modales.ToList()) Cerrar(m.Ventana);

        VentanaRaiz = ventana;
        var ancho = ventana.Width;
        var alto = ventana.Height;
        ventana.ClearValue(WidthProperty);
        ventana.ClearValue(HeightProperty);
        ventana.ClearValue(MinWidthProperty);
        ventana.ClearValue(MinHeightProperty);

        if (ocuparTodo)
        {
            _raiz.Content = ventana;
        }
        else
        {
            // Ventanas pequeñas (login): tarjeta centrada sobre el fondo de la app.
            _raiz.Content = new Border
            {
                [!BackgroundProperty] = new Avalonia.Data.Binding("Background") { Source = ventana },
                Child = new Border
                {
                    Width = double.IsNaN(ancho) ? 480 : ancho,
                    Height = double.IsNaN(alto) ? 660 : alto,
                    MaxWidth = 10000,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    ClipToBounds = true,
                    Child = ventana
                }
            };
        }
        ventana.EstaAbierta = true;
        ventana.NotificarAbierta();
        // Sin foco dentro de la ventana los atajos (F1–F8) no llegan: se pide al adjuntarse al árbol visual.
        ventana.AttachedToVisualTree += (_, _) =>
            Avalonia.Threading.Dispatcher.UIThread.Post(() => ventana.Focus());
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ventana.Focus());
    }

    internal void Abrir(DemoWindow ventana)
    {
        if (ventana.EstaAbierta) return;
        if (VentanaRaiz is null) { MostrarRaiz(ventana, ocuparTodo: true); return; }

        var ancho = ventana.Width;
        var alto = ventana.Height;
        var minAncho = ventana.MinWidth;
        var minAlto = ventana.MinHeight;
        var maxAlto = ventana.MaxHeight;
        ventana.ClearValue(WidthProperty);
        ventana.ClearValue(HeightProperty);
        ventana.ClearValue(MinWidthProperty);
        ventana.ClearValue(MinHeightProperty);
        ventana.ClearValue(MaxHeightProperty);
        ventana.HorizontalAlignment = HorizontalAlignment.Stretch;
        ventana.VerticalAlignment = VerticalAlignment.Stretch;

        var traslacion = new TranslateTransform();
        var titulo = new TextBlock
        {
            [!TextBlock.TextProperty] = new Avalonia.Data.Binding(nameof(DemoWindow.Title)) { Source = ventana },
            Foreground = new SolidColorBrush(Color.Parse("#E2E8F0")),
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var cerrar = new Button
        {
            Content = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse("M0,0 L10,10 M10,0 L0,10"),
                Stroke = new SolidColorBrush(Color.Parse("#94A3B8")),
                StrokeThickness = 1.6,
                Width = 10,
                Height = 10,
                Stretch = Stretch.Fill
            },
            Width = 34,
            Height = 28,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = new SolidColorBrush(Color.Parse("#94A3B8")),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        cerrar.Click += (_, _) => ventana.Close();

        var barra = new Grid
        {
            Height = 36,
            Background = new SolidColorBrush(Color.Parse("#0F1623")),
            Cursor = new Cursor(StandardCursorType.SizeAll)
        };
        barra.Children.Add(new Border { Margin = new Thickness(14, 0, 44, 0), Child = titulo });
        barra.Children.Add(cerrar);

        Point? origenArrastre = null;
        barra.PointerPressed += (_, e) =>
        {
            if (e.Source is Button) return;
            origenArrastre = e.GetPosition(this);
            e.Pointer.Capture(barra);
        };
        barra.PointerMoved += (_, e) =>
        {
            if (origenArrastre is not { } o) return;
            var p = e.GetPosition(this);
            traslacion.X += p.X - o.X;
            traslacion.Y += p.Y - o.Y;
            origenArrastre = p;
        };
        barra.PointerReleased += (_, e) => { origenArrastre = null; e.Pointer.Capture(null); };

        var contenido = new DockPanel();
        DockPanel.SetDock(barra, Dock.Top);
        contenido.Children.Add(barra);
        contenido.Children.Add(ventana);

        var marco = new Border
        {
            Child = contenido,
            ClipToBounds = true,
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.Parse("#334155")),
            Background = new SolidColorBrush(Color.Parse("#0C0F17")),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransform = traslacion,
            BoxShadow = BoxShadows.Parse("0 12 48 0 #99000000"),
            Width = double.IsNaN(ancho) ? double.NaN : ancho,
            MinWidth = Math.Min(minAncho, 320)
        };
        if (!double.IsNaN(alto) && ventana.SizeToContent == SizeToContent.Manual) marco.Height = alto + 36;
        if (!double.IsNaN(maxAlto) && !double.IsInfinity(maxAlto)) marco.MaxHeight = maxAlto + 36;
        if (double.IsNaN(ancho)) marco.Width = 520;

        // Nunca más grande que el área visible.
        void Ajustar()
        {
            marco.MaxWidth = Math.Max(300, Bounds.Width - 24);
            var tope = Math.Max(240, Bounds.Height - 24);
            marco.MaxHeight = double.IsNaN(marco.MaxHeight) || double.IsInfinity(marco.MaxHeight)
                ? tope : Math.Min(marco.MaxHeight, tope);
        }
        Ajustar();
        marco.AttachedToVisualTree += (_, _) => Ajustar();

        var fondo = new Grid { Background = new SolidColorBrush(Color.Parse("#99000000")) };
        fondo.Children.Add(marco);
        _capaModales.Children.Add(fondo);
        _modales.Add((ventana, marco));
        ventana.EstaAbierta = true;
        ventana.NotificarAbierta();
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ventana.Focus());
    }

    internal void Cerrar(DemoWindow ventana)
    {
        if (!ventana.EstaAbierta) return;
        ventana.EstaAbierta = false;

        var idx = _modales.FindIndex(m => m.Ventana == ventana);
        if (idx >= 0)
        {
            var marco = _modales[idx].Marco;
            _modales.RemoveAt(idx);
            if (marco.Parent is Panel p) _capaModales.Children.Remove(p);
            if (marco.Child is DockPanel dp) dp.Children.Remove(ventana);
        }
        else if (ventana == VentanaRaiz)
        {
            VentanaRaiz = null;
            _raiz.Content = null;
        }
        ventana.NotificarCerrada();
    }
}
