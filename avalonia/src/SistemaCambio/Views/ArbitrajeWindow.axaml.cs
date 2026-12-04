using SistemaCambio.Hosting;
using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using SistemaCambio.ApiClient;
using SistemaCambio.Services;
using SistemaCambio.Services.Offline;
using SistemaCambio.ViewModels;
using SistemaCambio.Views.Helpers;

namespace SistemaCambio.Views
{
    public partial class ArbitrajeWindow : DemoWindow
    {
        private readonly Control[] _orden;

        public ArbitrajeWindow()
        {
            InitializeComponent();
            WindowSizing.AjustarAEspacioDisponible(this);
            NotificationService.Initialize(notificationPanel);
            Closed += (_, _) => (Owner as MainWindow)?.RestaurarNotificationPanel();

            var apiClient = App.Services.GetRequiredService<ICasaCambioApiClient>();
            var offlineService = App.Services.GetRequiredService<IOfflineOperacionService>();
            var viewModel = new ArbitrajeViewModel(apiClient, offlineService, new WindowDialogService(this));
            DataContext = viewModel;

            CuentaAutoComplete.Configurar(cmbCuentaCompra, tag =>
            {
                if (DataContext is ArbitrajeViewModel vm)
                    vm.CuentaAcreditaCompra = tag;
            });
            CuentaAutoComplete.Configurar(cmbCuentaVenta, tag =>
            {
                if (DataContext is ArbitrajeViewModel vm)
                    vm.CuentaDebitaVenta = tag;
            });

            cmbCuentaCompra.ItemsSource = viewModel.CuentasCompra;
            CuentaAutoComplete.Seleccionar(cmbCuentaCompra, viewModel.CuentaAcreditaCompra);
            cmbCuentaVenta.ItemsSource = viewModel.CuentasVenta;
            CuentaAutoComplete.Seleccionar(cmbCuentaVenta, viewModel.CuentaDebitaVenta);

            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ArbitrajeViewModel.CuentasCompra))
                    cmbCuentaCompra.ItemsSource = viewModel.CuentasCompra;
                if (e.PropertyName == nameof(ArbitrajeViewModel.CuentaAcreditaCompra))
                    CuentaAutoComplete.Seleccionar(cmbCuentaCompra, viewModel.CuentaAcreditaCompra);
                if (e.PropertyName == nameof(ArbitrajeViewModel.CuentasVenta))
                    cmbCuentaVenta.ItemsSource = viewModel.CuentasVenta;
                if (e.PropertyName == nameof(ArbitrajeViewModel.CuentaDebitaVenta))
                    CuentaAutoComplete.Seleccionar(cmbCuentaVenta, viewModel.CuentaDebitaVenta);
            };

            cmbCuentaCompra.LostFocus += (_, _) =>
            {
                if (DataContext is ArbitrajeViewModel vm)
                    vm.CuentaAcreditaCompra = CuentaAutoComplete.ObtenerSeleccion(cmbCuentaCompra);
            };
            cmbCuentaVenta.LostFocus += (_, _) =>
            {
                if (DataContext is ArbitrajeViewModel vm)
                    vm.CuentaDebitaVenta = CuentaAutoComplete.ObtenerSeleccion(cmbCuentaVenta);
            };

            _orden = [cmbMonedaCompra, txtMontoCompra, txtCotizacionCompra, cmbCuentaCompra,
                      cmbMonedaVenta, txtMontoVenta, txtCotizacionVenta, cmbCuentaVenta,
                      cmbTipoOperacion, txtObservaciones, btnAceptar];
            AddHandler(KeyDownEvent, Window_KeyDown, RoutingStrategies.Tunnel);

            viewModel.OperacionGuardada += (idCompra, idVenta, isOffline, mensaje) =>
            {
                if (isOffline)
                    NotificationService.Warning("Guardada offline", mensaje);
                else
                    NotificationService.Success("Arbitraje registrado", $"Compra OP-{idCompra:D5} / Venta OP-{idVenta:D5}");
            };
            viewModel.SolicitarCierre += Close;
        }

        private void BtnCancelar_Click(object? sender, RoutedEventArgs e) => Close();

        private void Window_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (e.Source is Control esc &&
                    esc.FindAncestorOfType<AutoCompleteBox>(includeSelf: true) is { IsDropDownOpen: true } acbEsc)
                { acbEsc.IsDropDownOpen = false; e.Handled = true; return; }
                Close(); e.Handled = true; return;
            }
            if (e.Key != Key.Down && e.Key != Key.Up && e.Key != Key.Enter) return;
            if (e.Source is ComboBox cb)
            {
                if (cb.IsDropDownOpen || e.Key != Key.Enter) return;
            }
            else if (e.Source is Control c &&
                     c.FindAncestorOfType<AutoCompleteBox>(includeSelf: true) is AutoCompleteBox acb &&
                     (acb.IsDropDownOpen || CuentaAutoComplete.TieneTextoPendiente(acb)))
            {
                return;
            }
            else if (e.Source is not (TextBox or ComboBox or AutoCompleteBox)) return;
            MoverFoco(e.Key == Key.Up ? -1 : 1);
            e.Handled = true;
        }

        private void MoverFoco(int delta)
        {
            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control;
            Control? actual = focused is not null && Array.IndexOf(_orden, focused) >= 0
                ? focused
                : focused?.FindAncestorOfType<AutoCompleteBox>(includeSelf: true);
            var idx = Array.IndexOf(_orden, actual);
            if (idx < 0) return;
            var next = idx + delta;
            if (next >= 0 && next < _orden.Length)
                _orden[next].Focus();
        }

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
            if (sender is not TextBox tb) return;
            if (string.IsNullOrWhiteSpace(tb.Text)) tb.Text = "0";
            if (tb.IsReadOnly) return;
            // Cotización necesita 5 decimales de precisión; los montos, 2 (igual que Pesos/Vuelto,
            // que ya se muestran formateados porque son campos calculados, no tipeados).
            int decimales = tb.Name?.Contains("Cotizacion", StringComparison.OrdinalIgnoreCase) == true ? 5 : 2;
            tb.Text = MontoHelper.Formatear(MontoHelper.Parsear(tb.Text), decimales);
        }
    }
}
