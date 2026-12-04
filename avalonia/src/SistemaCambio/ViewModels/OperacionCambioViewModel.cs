using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CasaCambio.Shared.DTOs;
using CasaCambio.Shared.Requests;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SistemaCambio.ApiClient;
using SistemaCambio.Services;
using SistemaCambio.Services.Offline;
using SistemaCambio.ViewModels.Models;
using SistemaCambio.Views.Helpers;

namespace SistemaCambio.ViewModels
{
    // Compra y Venta eran dos clases casi idénticas (mismos campos, misma validación, mismo
    // cálculo) con Compra/Venta invertidos — el único fix de I12 fue unificarlas acá, con
    // _esCompra decidiendo los 5 puntos donde realmente difieren: qué lado es ARS (fijo) vs.
    // divisa (filtrado por moneda), qué campo de cotización usar, si se valida rentabilidad
    // PPP (solo Venta), cómo se arma el CrearOperacionRequest, y qué método de
    // IOfflineOperacionService llamar. Todo lo demás es una sola implementación compartida.
    public partial class OperacionCambioViewModel : ViewModelBase
    {
        private readonly ICasaCambioApiClient _apiClient;
        private readonly IOfflineOperacionService _offlineService;
        private readonly IDialogService _dialogService;
        private readonly bool _esCompra;

        private List<CuentaDto> _todasLasCuentas = new();
        private decimal _cotizacionDia;
        private bool _recalculando;
        // "ARS" como default defensivo si todavía no cargó la respuesta del servidor — coincide con
        // el default de MonedaLocalHelper del lado servidor, no es un valor mágico distinto.
        private string _monedaLocal = "ARS";

        [ObservableProperty] private List<MonedaDto> _monedasDisponibles = new();
        [ObservableProperty] private MonedaDto? _monedaSeleccionada;
        [ObservableProperty] private string _monedaNombre = "";

        [ObservableProperty] private List<CuentaMonedaTag> _cuentasAcredita = new();
        [ObservableProperty] private List<CuentaMonedaTag> _cuentasDebita = new();
        [ObservableProperty] private CuentaMonedaTag? _cuentaAcredita;
        [ObservableProperty] private CuentaMonedaTag? _cuentaDebita;

        [ObservableProperty] private string _monedaExtranjeraTexto = "0";
        [ObservableProperty] private string _cotizacionTexto = "0";
        [ObservableProperty] private string _pesosTexto = "0";
        [ObservableProperty] private string _ingresaTexto = "0";
        [ObservableProperty] private string _vueltoTexto = "0";

        [ObservableProperty] private string? _observaciones;

        [ObservableProperty] private bool _mostrarError;
        [ObservableProperty] private string _mensajeError = "";

        public ICommand AceptarCommand { get; }

        public event Action<int, bool, string>? OperacionGuardada;
        public event Action? SolicitarCierre;

        public OperacionCambioViewModel(ICasaCambioApiClient apiClient, IOfflineOperacionService offlineService, IDialogService dialogService, bool esCompra)
        {
            _apiClient = apiClient;
            _offlineService = offlineService;
            _dialogService = dialogService;
            _esCompra = esCompra;
            AceptarCommand = new AsyncRelayCommand(AceptarAsync);
            _ = CargarDatosAsync();
        }

        // ── Carga inicial ────────────────────────────────────────────

        private async Task CargarDatosAsync()
        {
            try
            {
                var cuentasTask = _apiClient.ObtenerCuentasAsync();
                var monedasTask = _apiClient.ObtenerMonedasAsync();
                var monedaLocalTask = _apiClient.ObtenerMonedaLocalAsync();
                await Task.WhenAll(cuentasTask, monedasTask, monedaLocalTask);
                _todasLasCuentas = cuentasTask.Result;
                _monedaLocal = monedaLocalTask.Result.Codigo;
                MonedasDisponibles = monedasTask.Result.Where(m => m.Codigo != _monedaLocal).OrderBy(m => m.Codigo).ToList();

                var tagsLocal = CuentaAutoComplete.ConstruirTags(_todasLasCuentas, _monedaLocal);
                var primeraLocal = CuentaAutoComplete.PrimeraCajaEfectivo(_todasLasCuentas, _monedaLocal, tagsLocal);
                // El lado moneda local es fijo (siempre Efectivo en esa moneda): Debita en Compra, Acredita en Venta.
                if (_esCompra) { CuentasDebita = tagsLocal; CuentaDebita = primeraLocal; }
                else { CuentasAcredita = tagsLocal; CuentaAcredita = primeraLocal; }

                if (MonedasDisponibles.Count > 0)
                    MonedaSeleccionada = MonedasDisponibles[0];
                else
                    FiltrarCuentasDivisa(null);
            }
            catch (Exception ex) { NotificationService.Error("Error al cargar datos", ex.Message); }
        }

        partial void OnMonedaSeleccionadaChanged(MonedaDto? value)
        {
            MonedaNombre = value?.Nombre ?? "";
            FiltrarCuentasDivisa(value?.Codigo);
            if (value != null)
                _ = CargarCotizacionDelDiaAsync(value.Codigo);
        }

        // El lado divisa es el que se filtra por la moneda seleccionada: Acredita en Compra
        // (la divisa entra), Debita en Venta (la divisa sale).
        private void FiltrarCuentasDivisa(string? monedaFiltro)
        {
            if (monedaFiltro == null)
            {
                if (_esCompra) { CuentasAcredita = new(); CuentaAcredita = null; }
                else { CuentasDebita = new(); CuentaDebita = null; }
                return;
            }
            var tags = CuentaAutoComplete.ConstruirTags(_todasLasCuentas, monedaFiltro);
            // Auto-selección: primera caja Efectivo con saldo en la moneda (ej. EFECTIVO USD)
            var primera = CuentaAutoComplete.PrimeraCajaEfectivo(_todasLasCuentas, monedaFiltro, tags);
            if (_esCompra) { CuentasAcredita = tags; CuentaAcredita = primera; }
            else { CuentasDebita = tags; CuentaDebita = primera; }
        }

        private async Task CargarCotizacionDelDiaAsync(string moneda)
        {
            try
            {
                var cotizaciones = await _apiClient.ObtenerCotizacionesHoyAsync();
                var cot = cotizaciones.FirstOrDefault(c => c.CodigoMoneda == moneda);
                if (cot != null)
                {
                    _cotizacionDia = _esCompra ? cot.CotizacionCompra : cot.CotizacionVenta;
                    CotizacionTexto = MontoHelper.Formatear(_cotizacionDia, 5);
                }
                else
                {
                    _cotizacionDia = 0;
                    CotizacionTexto = "0";
                }
            }
            catch (Exception ex) { AppLogger.Warn("CargarCotizacionDelDiaAsync", ex); }
        }

        // ── Cálculo reactivo ─────────────────────────────────────────

        partial void OnMonedaExtranjeraTextoChanged(string value) => Recalcular();
        partial void OnCotizacionTextoChanged(string value) => Recalcular();
        partial void OnIngresaTextoChanged(string value) => Recalcular();

        private void Recalcular()
        {
            if (_recalculando) return;
            _recalculando = true;
            try
            {
                decimal monedaExtranjera = MontoHelper.Parsear(MonedaExtranjeraTexto);
                decimal cotizacion = MontoHelper.Parsear(CotizacionTexto);
                decimal pesos = Math.Round(monedaExtranjera * cotizacion, 2, MidpointRounding.AwayFromZero);
                PesosTexto = MontoHelper.Formatear(pesos, 2);

                decimal ingresa = MontoHelper.Parsear(IngresaTexto);
                VueltoTexto = MontoHelper.Formatear(ingresa - pesos, 2);
            }
            catch (OverflowException)
            {
                PesosTexto = "0";
                VueltoTexto = "0";
            }
            finally { _recalculando = false; }
        }

        // ── Validación ───────────────────────────────────────────────

        private bool ValidarCampos()
        {
            if (MonedaSeleccionada == null)
            {
                NotificationService.Warning("Sin moneda", _esCompra ? "Seleccione la moneda a comprar." : "Seleccione la moneda a vender.");
                return false;
            }
            decimal monedaExtranjera = MontoHelper.Parsear(MonedaExtranjeraTexto);
            if (monedaExtranjera <= 0)
            {
                NotificationService.Warning("Campo requerido", "Ingrese un monto en moneda extranjera mayor a cero.");
                return false;
            }
            decimal cotizacion = MontoHelper.Parsear(CotizacionTexto);
            if (cotizacion <= 0)
            {
                NotificationService.Warning("Campo requerido", "Ingrese una cotización válida.");
                return false;
            }

            var cuentaDivisa = _esCompra ? CuentaAcredita : CuentaDebita;
            if (cuentaDivisa == null)
            {
                NotificationService.Warning("Selección incompleta", _esCompra
                    ? "Seleccione la cuenta donde se acreditará la divisa."
                    : "Seleccione la cuenta de divisa a debitar.");
                return false;
            }
            var cuentaArs = _esCompra ? CuentaDebita : CuentaAcredita;
            if (cuentaArs == null)
            {
                NotificationService.Warning("Sin cuenta ARS", _esCompra
                    ? "Seleccione la cuenta ARS a debitar."
                    : "Seleccione la cuenta ARS a acreditar.");
                return false;
            }
            return true;
        }

        // ── Aceptar ──────────────────────────────────────────────────

        private async Task AceptarAsync()
        {
            MostrarError = false;
            MensajeError = "";

            if (!ValidarCampos()) return;

            decimal monedaExtranjera = MontoHelper.Parsear(MonedaExtranjeraTexto);
            decimal cotizacion = MontoHelper.Parsear(CotizacionTexto);
            decimal pesos = MontoHelper.Parsear(PesosTexto);
            var cuentaDivisa = (_esCompra ? CuentaAcredita : CuentaDebita)!;
            var cuentaArs = (_esCompra ? CuentaDebita : CuentaAcredita)!;

            // Confirmación explícita: evita que un Enter accidental dispare la operación sin revisar
            var confirmar = await _dialogService.ConfirmarAsync(
                _esCompra ? "Confirmar Compra" : "Confirmar Venta",
                _esCompra
                    ? $"Comprar {MontoHelper.Formatear(monedaExtranjera, 2)} {cuentaDivisa.Moneda} a {MontoHelper.Formatear(cotizacion, 5)}\n" +
                      $"Acredita en: {cuentaDivisa.NombreCuenta}\n" +
                      $"Debita ${MontoHelper.Formatear(pesos, 2)} de: {cuentaArs.NombreCuenta}\n\n¿Confirmar la operación?"
                    : $"Vender {MontoHelper.Formatear(monedaExtranjera, 2)} {cuentaDivisa.Moneda} a {MontoHelper.Formatear(cotizacion, 5)}\n" +
                      $"Debita de: {cuentaDivisa.NombreCuenta}\n" +
                      $"Acredita ${MontoHelper.Formatear(pesos, 2)} en: {cuentaArs.NombreCuenta}\n\n¿Confirmar la operación?",
                "Confirmar");
            if (!confirmar) return;

            // Advertencia cotización inusual (>5% del precio del día)
            if (_cotizacionDia > 0)
            {
                decimal diffPct = Math.Abs(cotizacion - _cotizacionDia) / _cotizacionDia * 100;
                if (diffPct > AppConstants.CotizacionDiffPctUmbral)
                {
                    var continuar = await _dialogService.ConfirmarAsync(
                        "Cotización inusual",
                        $"La cotización ingresada ({cotizacion:N5}) difiere un {diffPct:N1}% de la cotización del día ({_cotizacionDia:N5}).\n\n¿Desea continuar?",
                        "Continuar de todas formas");
                    if (!continuar) return;
                }
            }

            // Advertencia PPP — solo aplica a Venta (vender por debajo del costo promedio)
            if (!_esCompra)
            {
                try
                {
                    var ppp = await _apiClient.ValidarVentaPPPAsync(cuentaDivisa.Moneda, cotizacion);
                    if (!ppp.EsRentable)
                    {
                        var continuar = await _dialogService.ConfirmarAsync(
                            "Venta por debajo del PPP",
                            $"Está vendiendo {cuentaDivisa.Moneda} a {cotizacion:N5} pero su costo promedio (PPP) es {ppp.PPP:N5}.\n" +
                            $"Pérdida estimada: ${Math.Abs(ppp.Ganancia):N2} por unidad.\n\n¿Desea continuar de todas formas?",
                            "Continuar de todas formas");
                        if (!continuar) return;
                    }
                }
                catch (Exception ex) { AppLogger.Warn("BtnAceptar_Click.PPP", ex); }
            }

            // Advertencia monto elevado
            if (pesos > AppConstants.MontoAltoARS)
            {
                var continuar = await _dialogService.ConfirmarAsync(
                    "Monto elevado",
                    $"El monto en {_monedaLocal} (${pesos:N2}) supera los $5.000.000.\n\n¿Desea continuar?",
                    "Continuar de todas formas");
                if (!continuar) return;
            }

            var request = _esCompra
                ? new CrearOperacionRequest
                {
                    CuentaOrigenId = cuentaArs.CuentaId,      // caja de moneda local que debita
                    CuentaDestinoId = cuentaDivisa.CuentaId,  // cuenta divisa que acredita
                    MonedaOrigen = _monedaLocal,
                    MonedaDestino = cuentaDivisa.Moneda,
                    MontoOrigen = pesos,
                    MontoDestino = monedaExtranjera,
                    Cotizacion = cotizacion,
                    Observaciones = Observaciones ?? "Compra de divisa"
                }
                : new CrearOperacionRequest
                {
                    CuentaOrigenId = cuentaDivisa.CuentaId,   // cuenta divisa que debita
                    CuentaDestinoId = cuentaArs.CuentaId,     // caja de moneda local que acredita
                    MonedaOrigen = cuentaDivisa.Moneda,
                    MonedaDestino = _monedaLocal,
                    MontoOrigen = monedaExtranjera,
                    MontoDestino = pesos,
                    Cotizacion = cotizacion,
                    Observaciones = Observaciones ?? "Venta de divisa"
                };

            try
            {
                var resultado = _esCompra
                    ? await _offlineService.GuardarCompraAsync(request)
                    : await _offlineService.GuardarVentaAsync(request);

                if (!resultado.Exitoso)
                {
                    MensajeError = resultado.Mensaje;
                    MostrarError = true;
                    return;
                }

                OperacionGuardada?.Invoke(resultado.OperacionId ?? 0, resultado.IsOffline, resultado.Mensaje);
                SolicitarCierre?.Invoke();
            }
            catch (Exception ex)
            {
                MensajeError = ex.Message;
                MostrarError = true;
            }
        }
    }
}
