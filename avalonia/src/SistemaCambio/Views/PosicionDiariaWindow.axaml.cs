using SistemaCambio.Hosting;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using SistemaCambio.ApiClient;
using SistemaCambio.Services;
using SistemaCambio.ViewModels;
using SistemaCambio.Views.Helpers;

namespace SistemaCambio.Views
{
    public partial class PosicionDiariaWindow : DemoWindow
    {
        public PosicionDiariaWindow()
        {
            InitializeComponent();
            WindowSizing.AjustarAEspacioDisponible(this);
            NotificationService.Initialize(notificationPanel);
            Closed += (_, _) => (Owner as MainWindow)?.RestaurarNotificationPanel();

            var apiClient = App.Services.GetRequiredService<ICasaCambioApiClient>();
            DataContext = new PosicionDiariaViewModel(apiClient);

            // El DataGrid, al procesar Up/Down el mismo, termina llamando This.Focus()
            // sobre sí mismo (ver ProcessDataGridKey en el DataGrid de Avalonia) — nunca
            // sobre la celda ni el TextBox de adentro. Por eso se intercepta en fase Tunnel
            // (antes de que el DataGrid la vea) y se maneja la navegación a mano.
            dgPosicion.AddHandler(KeyDownEvent, DgPosicion_PreviewKeyDown, RoutingStrategies.Tunnel);
        }

        private void DgPosicion_PreviewKeyDown(object? sender, KeyEventArgs e)
        {
            bool esVertical = e.Key == Key.Up || e.Key == Key.Down;
            bool esHorizontal = e.Key == Key.Left || e.Key == Key.Right;
            if (!esVertical && !esHorizontal) return;
            if (e.Source is not TextBox actual || actual.Tag is not string columnaActual) return;
            if (DataContext is not PosicionDiariaViewModel vm) return;
            if (actual.DataContext is not PosicionDiariaItem itemActual) return;

            var itemDestino = itemActual;
            var columnaDestino = columnaActual;

            if (esVertical)
            {
                int indice = vm.Items.IndexOf(itemActual);
                if (indice < 0) return;
                int indiceDestino = e.Key == Key.Up ? indice - 1 : indice + 1;
                if (indiceDestino < 0 || indiceDestino >= vm.Items.Count) return;
                itemDestino = vm.Items[indiceDestino];
            }
            else
            {
                // Izquierda/Derecha solo saltan de columna si el cursor ya está en el borde
                // del texto en esa dirección; si no, se deja mover el cursor normalmente
                // dentro del campo (edición de texto de toda la vida).
                bool enBordeIzquierdo = actual.CaretIndex == 0;
                bool enBordeDerecho = actual.CaretIndex >= (actual.Text?.Length ?? 0);
                if (e.Key == Key.Left && !enBordeIzquierdo) return;
                if (e.Key == Key.Right && !enBordeDerecho) return;

                // Solo hay dos columnas editables (Inicial/Final): izquierda/derecha alternan entre ellas.
                columnaDestino = columnaActual == "Inicial" ? "Final" : "Inicial";
            }

            var destino = dgPosicion.GetVisualDescendants().OfType<TextBox>()
                .FirstOrDefault(tb => tb.Tag as string == columnaDestino && ReferenceEquals(tb.DataContext, itemDestino));
            if (destino == null) return;

            destino.Focus();
            e.Handled = true;
        }

        private void BtnCerrar_Click(object? sender, RoutedEventArgs e) => Close();

        public void TextBox_GotFocus(object? sender, GotFocusEventArgs e)
        {
            if (sender is not TextBox tb) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (MontoHelper.Parsear(tb.Text) == 0)
                    tb.Clear();
                else
                    tb.SelectAll();
            });
        }

        public void TextBox_LostFocus(object? sender, RoutedEventArgs e)
        {
            if (sender is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
                tb.Text = "0";
        }
    }
}
