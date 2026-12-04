using SistemaCambio.Hosting;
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
using System;

namespace SistemaCambio.Views
{
    public partial class VentaWindow : DemoWindow
    {
        private readonly Control[] _orden;
        private bool _actualizandoDesdeCombo;

        public VentaWindow()
        {
            InitializeComponent();
            WindowSizing.AjustarAEspacioDisponible(this);
            CuentaAutoComplete.Configurar(cmbCuentaDebitar, tag =>
            {
                if (DataContext is OperacionCambioViewModel vm)
                    vm.CuentaDebita = tag;
            });
            CuentaAutoComplete.Configurar(cmbCuentaAcreditar, tag =>
            {
                if (DataContext is OperacionCambioViewModel vm)
                    vm.CuentaAcredita = tag;
            });
            _orden = [cmbMoneda, txtMonedaExtranjera, cmbCuentaDebitar,
                      txtCotizacion, txtIngresa, cmbCuentaAcreditar,
                      txtObservaciones, cmbTipoOperacion, btnAceptar];
            AddHandler(KeyDownEvent, Window_KeyDown, RoutingStrategies.Tunnel);
            NotificationService.Initialize(notificationPanel);
            Closed += (_, _) => (Owner as MainWindow)?.RestaurarNotificationPanel();

            var apiClient = App.Services.GetRequiredService<ICasaCambioApiClient>();
            var offlineService = App.Services.GetRequiredService<IOfflineOperacionService>();
            var dialogService = new WindowDialogService(this);
            var viewModel = new OperacionCambioViewModel(apiClient, offlineService, dialogService, esCompra: false);
            DataContext = viewModel;

            viewModel.OperacionGuardada += (operacionId, isOffline, mensaje) =>
            {
                if (isOffline)
                    NotificationService.Warning("Guardada offline", mensaje);
                else
                    NotificationService.OperacionGuardada("Venta", operacionId);
            };
            viewModel.SolicitarCierre += Close;

            // Sincroniza la selección de cuenta del ViewModel con los AutoCompleteBox
            // (no se puede bindear CuentaMonedaTag por TwoWay a Configurar/Seleccionar sin pasar por el helper).
            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(OperacionCambioViewModel.CuentasDebita))
                    cmbCuentaDebitar.ItemsSource = viewModel.CuentasDebita;
                if (e.PropertyName == nameof(OperacionCambioViewModel.CuentaDebita))
                    CuentaAutoComplete.Seleccionar(cmbCuentaDebitar, viewModel.CuentaDebita);
                if (e.PropertyName == nameof(OperacionCambioViewModel.CuentasAcredita))
                    cmbCuentaAcreditar.ItemsSource = viewModel.CuentasAcredita;
                if (e.PropertyName == nameof(OperacionCambioViewModel.CuentaAcredita))
                    CuentaAutoComplete.Seleccionar(cmbCuentaAcreditar, viewModel.CuentaAcredita);
                if (e.PropertyName == nameof(OperacionCambioViewModel.MonedaNombre))
                {
                    _actualizandoDesdeCombo = true;
                    txtMonedaNombre.Text = viewModel.MonedaNombre;
                    _actualizandoDesdeCombo = false;
                }
            };

            // Estado inicial: en la demo el ViewModel ya terminó de cargar antes de suscribirse.
            cmbCuentaAcreditar.ItemsSource = viewModel.CuentasAcredita;
            CuentaAutoComplete.Seleccionar(cmbCuentaAcreditar, viewModel.CuentaAcredita);
            cmbCuentaDebitar.ItemsSource = viewModel.CuentasDebita;
            CuentaAutoComplete.Seleccionar(cmbCuentaDebitar, viewModel.CuentaDebita);
            txtMonedaNombre.Text = viewModel.MonedaNombre;

            cmbCuentaDebitar.LostFocus += (_, _) =>
            {
                if (DataContext is OperacionCambioViewModel vm)
                    vm.CuentaDebita = CuentaAutoComplete.ObtenerSeleccion(cmbCuentaDebitar);
            };
            cmbCuentaAcreditar.LostFocus += (_, _) =>
            {
                if (DataContext is OperacionCambioViewModel vm)
                    vm.CuentaAcredita = CuentaAutoComplete.ObtenerSeleccion(cmbCuentaAcreditar);
            };
        }

        // ── Sincronización combo/textbox de Moneda (UI, no negocio) ───
        // cmbMoneda bindea ItemsSource/SelectedItem directo al VM (ver .axaml);
        // acá solo se resuelve el eco con el TextBox de nombre libre.

        private void TxtMoneda_TextChanged(object? sender, TextChangedEventArgs e)
        {
            if (_actualizandoDesdeCombo) return;
            if (DataContext is not OperacionCambioViewModel vm) return;
            var match = MonedaSearch.BuscarPorNombre(txtMonedaNombre.Text ?? "", vm.MonedasDisponibles);
            if (match == null) return;
            if (cmbMoneda.SelectedItem != match)
                cmbMoneda.SelectedItem = match;
        }

        private void TxtMoneda_LostFocus(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not OperacionCambioViewModel vm || vm.MonedaSeleccionada == null) return;
            var match = MonedaSearch.BuscarPorNombre(txtMonedaNombre.Text ?? "", vm.MonedasDisponibles);
            if (match == null)
            {
                _actualizandoDesdeCombo = true;
                txtMonedaNombre.Text = vm.MonedaSeleccionada.Nombre;
                _actualizandoDesdeCombo = false;
            }
        }

        // ── UX de campos numéricos ─────────────────────────────────────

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

        private void BotonCancelar_Click(object? sender, RoutedEventArgs e) => Close();

        // ── Navegación por teclado ───────────────────────────────────

        private void Window_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (e.Source is Control esc &&
                    esc.FindAncestorOfType<AutoCompleteBox>(includeSelf: true) is { IsDropDownOpen: true } acbEsc)
                { acbEsc.IsDropDownOpen = false; e.Handled = true; return; }
                Close(); e.Handled = true; return;
            }
            // Enter avanza al siguiente campo (como Tab/flecha abajo) en vez de disparar Aceptar directo,
            // para que un Enter apretado sin querer no envíe la operación sin revisar.
            if (e.Key != Key.Down && e.Key != Key.Up && e.Key != Key.Enter) return;
            if (e.Source is ComboBox cb && cb.IsDropDownOpen) return;
            if (e.Source is Control c &&
                c.FindAncestorOfType<AutoCompleteBox>(includeSelf: true) is AutoCompleteBox acb &&
                (acb.IsDropDownOpen || CuentaAutoComplete.TieneTextoPendiente(acb)))
            {
                return;
            }
            if (e.Source is not (TextBox or ComboBox or AutoCompleteBox)) return;
            MoverFoco(e.Key == Key.Up ? -1 : 1);
            e.Handled = true;
        }

        private void MoverFoco(int delta)
        {
            var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control;
            // El foco real puede estar en el TextBox interno de un AutoCompleteBox
            Control? actual = focused is not null && Array.IndexOf(_orden, focused) >= 0
                ? focused
                : focused?.FindAncestorOfType<AutoCompleteBox>(includeSelf: true);
            var idx = Array.IndexOf(_orden, actual);
            if (idx < 0) return;
            var next = idx + delta;
            if (next >= 0 && next < _orden.Length)
                _orden[next].Focus();
        }
    }
}
