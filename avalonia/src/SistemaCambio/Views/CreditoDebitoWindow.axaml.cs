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
    public partial class CreditoDebitoWindow : DemoWindow
    {
        private readonly Control[] _orden;
        private bool _actualizandoDesdeCombo;

        public CreditoDebitoWindow()
        {
            InitializeComponent();
            WindowSizing.AjustarAEspacioDisponible(this);
            CuentaAutoComplete.Configurar(cmbCredito, tag =>
            {
                if (DataContext is CreditoDebitoViewModel vm)
                    vm.CuentaCredito = tag;
            });
            CuentaAutoComplete.Configurar(cmbDebito, tag =>
            {
                if (DataContext is CreditoDebitoViewModel vm)
                    vm.CuentaDebito = tag;
            });
            _orden = [cmbMoneda, cmbCredito, txtImporteCredito, txtCotizacionCredito,
                      cmbDebito, txtImporteDebito, txtCotizacionDebito, txtObservaciones, btnAceptar];
            AddHandler(KeyDownEvent, Window_KeyDown, RoutingStrategies.Tunnel);
            NotificationService.Initialize(notificationPanel);
            Closed += (_, _) => (Owner as MainWindow)?.RestaurarNotificationPanel();

            var apiClient = App.Services.GetRequiredService<ICasaCambioApiClient>();
            var offlineService = App.Services.GetRequiredService<IOfflineOperacionService>();
            var dialogService = new WindowDialogService(this);
            var viewModel = new CreditoDebitoViewModel(apiClient, offlineService, dialogService);
            DataContext = viewModel;

            viewModel.OperacionGuardada += (operacionId, isOffline, mensaje) =>
            {
                if (isOffline)
                    NotificationService.Warning("Guardada offline", mensaje);
                else
                    NotificationService.OperacionGuardada("Crédito/Débito", operacionId);
            };
            viewModel.SolicitarCierre += Close;

            // Sincroniza la selección de cuenta del ViewModel con los AutoCompleteBox
            // (no se puede bindear CuentaMonedaTag por TwoWay a Configurar/Seleccionar sin pasar por el helper).
            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(CreditoDebitoViewModel.CuentasDisponibles))
                {
                    cmbCredito.ItemsSource = viewModel.CuentasDisponibles;
                    cmbDebito.ItemsSource = viewModel.CuentasDisponibles;
                }
                if (e.PropertyName == nameof(CreditoDebitoViewModel.CuentaCredito))
                    CuentaAutoComplete.Seleccionar(cmbCredito, viewModel.CuentaCredito);
                if (e.PropertyName == nameof(CreditoDebitoViewModel.CuentaDebito))
                    CuentaAutoComplete.Seleccionar(cmbDebito, viewModel.CuentaDebito);
                if (e.PropertyName == nameof(CreditoDebitoViewModel.MonedaNombre))
                {
                    _actualizandoDesdeCombo = true;
                    txtMonedaDescripcion.Text = viewModel.MonedaNombre;
                    _actualizandoDesdeCombo = false;
                }
            };

            cmbCredito.ItemsSource = viewModel.CuentasDisponibles;
            cmbDebito.ItemsSource = viewModel.CuentasDisponibles;
            CuentaAutoComplete.Seleccionar(cmbCredito, viewModel.CuentaCredito);
            CuentaAutoComplete.Seleccionar(cmbDebito, viewModel.CuentaDebito);
            txtMonedaDescripcion.Text = viewModel.MonedaNombre;

            cmbCredito.LostFocus += (_, _) =>
            {
                if (DataContext is CreditoDebitoViewModel vm)
                    vm.CuentaCredito = CuentaAutoComplete.ObtenerSeleccion(cmbCredito);
            };
            cmbDebito.LostFocus += (_, _) =>
            {
                if (DataContext is CreditoDebitoViewModel vm)
                    vm.CuentaDebito = CuentaAutoComplete.ObtenerSeleccion(cmbDebito);
            };
        }

        // ── Sincronización combo/textbox de Moneda (UI, no negocio) ───
        // cmbMoneda bindea ItemsSource/SelectedItem directo al VM (ver .axaml);
        // acá solo se resuelve el eco con el TextBox de nombre libre.

        private void TxtMoneda_TextChanged(object? sender, TextChangedEventArgs e)
        {
            if (_actualizandoDesdeCombo) return;
            if (DataContext is not CreditoDebitoViewModel vm) return;
            var match = MonedaSearch.BuscarPorNombre(txtMonedaDescripcion.Text ?? "", vm.MonedasDisponibles);
            if (match == null) return;
            if (cmbMoneda.SelectedItem != match)
                cmbMoneda.SelectedItem = match;
        }

        private void TxtMoneda_LostFocus(object? sender, RoutedEventArgs e)
        {
            if (DataContext is not CreditoDebitoViewModel vm || vm.MonedaSeleccionada == null) return;
            var match = MonedaSearch.BuscarPorNombre(txtMonedaDescripcion.Text ?? "", vm.MonedasDisponibles);
            if (match == null)
            {
                _actualizandoDesdeCombo = true;
                txtMonedaDescripcion.Text = vm.MonedaSeleccionada.Nombre;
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

        private void BtnCancelar_Click(object? sender, RoutedEventArgs e) => Close();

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
            if (e.Source is ComboBox cb)
            {
                // Un ComboBox cerrado usa flecha abajo/arriba para abrir su propio desplegable;
                // si lo interceptamos acá, el usuario nunca puede abrirlo con teclado.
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
