using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using CasaCambio.Shared.DTOs;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SistemaCambio.ApiClient;
using SistemaCambio.Services;
using SistemaCambio.ViewModels.Models;

namespace SistemaCambio.ViewModels
{
    public class SaldoInfo
    {
        public string Moneda { get; set; } = "";
        public decimal Saldo { get; set; }

        // Cualquier cuenta puede deberle a cualquier otra — el signo del saldo es lo único que
        // importa para mostrar deuda: negativo en rojo, positivo en verde (ver SaldoFormatoHelper).
        public string SaldoFormatted => SaldoFormatoHelper.Formatear(Saldo);
        public string ColorHex => SaldoFormatoHelper.ColorPorSigno(Saldo);
    }

    public class CuentaGrupoItem
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Tipo { get; set; } = "";
        public string SaldosResumen { get; set; } = "";
        public int CantidadMonedas { get; set; }
        public List<SaldoInfo> Saldos { get; set; } = new();
        public bool TieneSaldos => Saldos.Count > 0;
        public bool NoTieneSaldos => Saldos.Count == 0;

        // Agrupación en Cuentas Overview: Efectivo y Cliente tienen su propia
        // sección; el resto (Banco, Proveedor, etc.) cae en "Generales".
        public string GrupoNombre => Tipo switch
        {
            "Efectivo" => "CUENTAS EFECTIVO",
            "Cliente" => "CUENTAS CLIENTE",
            _ => "GENERALES"
        };
        public int GrupoOrden => Tipo switch { "Efectivo" => 0, "Cliente" => 1, _ => 2 };
    }

    public partial class MainWindowViewModel : ViewModelBase
    {
        private readonly ICasaCambioApiClient _apiClient;
        private List<CuentaGrupoItem> _cuentasTodas = new();

        [ObservableProperty]
        private ObservableCollection<CuentaGrupoItem> cuentas;

        [ObservableProperty] private string textoBusqueda = "";
        [ObservableProperty] private string filtroTipoSeleccionado = "Todos los Tipos";
        [ObservableProperty] private string filtroMonedaSeleccionada = "Todas las Monedas";
        // Cualquier cuenta puede terminar debiéndole a otra (no solo Cliente/Proveedor) — este
        // filtro no distingue tipo de cuenta, solo si tiene algún saldo negativo en cualquier moneda.
        [ObservableProperty] private bool soloConDeuda;

        public List<string> TiposFiltro { get; } = new() { "Todos los Tipos", "Efectivo", "Banco", "Cliente", "Proveedor" };

        // Se puebla en CargarDatosAsync con el catálogo real de monedas — antes era una lista fija
        // ("USD", "EUR", "ARS") que no coincidía con las monedas realmente configuradas en cada
        // instalación, dejando el filtro inútil para cualquier código distinto de esos tres.
        [ObservableProperty] private List<string> monedasFiltro = new() { "Todas las Monedas" };

        [ObservableProperty]
        private int cuentasCount;

        [ObservableProperty] private bool _diaCerrado;

        public ICommand LimpiarFiltrosCommand { get; }
        public ICommand AbrirArbitrajeCommand { get; }
        public ICommand AbrirCuentasCommand { get; }
        public ICommand AbrirCompraCommand { get; }
        public ICommand AbrirVentaCommand { get; }
        public ICommand AbrirCreditoDebitoCommand { get; }
        public ICommand AbrirArqueoCommand { get; }
        public ICommand AbrirMovimientosCommand { get; }
        public ICommand VerDetalleCuentaCommand { get; }
        public ICommand EditarCuentaCommand { get; }
        public ICommand EliminarCuentaCommand { get; }

        public event Action<string>? SolicitarAbrirVentana;
        public event Action<int>? SolicitarDetalleCuenta;
        public event Action<int>? SolicitarEdicionCuenta;
        public event Action<string, string>? MostrarMensajeEvent;
        public event Func<string, string, System.Threading.Tasks.Task<bool>>? MostrarConfirmacionEvent;

        public MainWindowViewModel(ICasaCambioApiClient apiClient)
        {
            _apiClient = apiClient;
            Cuentas = new ObservableCollection<CuentaGrupoItem>();

            LimpiarFiltrosCommand = new RelayCommand(() =>
            {
                TextoBusqueda = "";
                FiltroTipoSeleccionado = "Todos los Tipos";
                FiltroMonedaSeleccionada = "Todas las Monedas";
                SoloConDeuda = false;
            });

            AbrirCuentasCommand = new RelayCommand(() => SolicitarAbrirVentana?.Invoke("Cuentas"));
            AbrirCompraCommand = new RelayCommand(() => SolicitarAbrirVentana?.Invoke("Compra"));
            AbrirVentaCommand = new RelayCommand(() => SolicitarAbrirVentana?.Invoke("Venta"));
            AbrirCreditoDebitoCommand = new RelayCommand(() => SolicitarAbrirVentana?.Invoke("CreditoDebito"));
            AbrirArbitrajeCommand = new RelayCommand(() => SolicitarAbrirVentana?.Invoke("Arbitraje"));
            AbrirArqueoCommand = new RelayCommand(() => SolicitarAbrirVentana?.Invoke("Arqueo"));
            AbrirMovimientosCommand = new RelayCommand(() => SolicitarAbrirVentana?.Invoke("Movimientos"));

            VerDetalleCuentaCommand = new RelayCommand<CuentaGrupoItem>(obj =>
            {
                if (obj != null) SolicitarDetalleCuenta?.Invoke(obj.Id);
            });

            EditarCuentaCommand = new RelayCommand<CuentaGrupoItem>(obj =>
            {
                if (obj != null) SolicitarEdicionCuenta?.Invoke(obj.Id);
            });

            EliminarCuentaCommand = new AsyncRelayCommand<CuentaGrupoItem>(async (obj) =>
            {
                if (obj == null || MostrarConfirmacionEvent == null) return;

                bool confirma = await MostrarConfirmacionEvent.Invoke(
                    "Eliminar Cuenta",
                    $"¿Está seguro que desea eliminar la cuenta \"{obj.Nombre}\"?\nEsta acción no se puede deshacer.");

                if (!confirma) return;

                try
                {
                    await _apiClient.EliminarCuentaAsync(obj.Id);
                    Cuentas.Remove(obj);
                    MostrarMensajeEvent?.Invoke("Éxito", $"La cuenta \"{obj.Nombre}\" fue eliminada.");
                }
                catch (HttpRequestException ex)
                {
                    MostrarMensajeEvent?.Invoke("Error", ex.Message);
                }
            });

            CargarDatosAsync();
            VerificarDiaCerradoAsync();
        }

        public async void VerificarDiaCerradoAsync()
        {
            try
            {
                var cierre = await _apiClient.ObtenerCierreHoyAsync();
                DiaCerrado = cierre?.Cerrado == true;
            }
            catch { DiaCerrado = false; }

            if (DiaCerrado)
            {
                NotificationService.Warning("Día cerrado", "Las operaciones del día están bloqueadas.");
            }
        }

        public string? GenerarCsvCuentas()
        {
            if (Cuentas == null || !Cuentas.Any()) return null;

            var sb = new StringBuilder();
            sb.AppendLine("ID,Cuenta,Tipo,Saldos");
            foreach (var c in Cuentas)
                sb.AppendLine($"{c.Id},\"{c.Nombre}\",{c.Tipo},\"{c.SaldosResumen}\"");
            return sb.ToString();
        }

        public void RefrescarDatos()
        {
            _cuentasTodas.Clear();
            Cuentas.Clear();
            TextoBusqueda = "";
            FiltroTipoSeleccionado = "Todos los Tipos";
            FiltroMonedaSeleccionada = "Todas las Monedas";
            CargarDatosAsync();
        }

        partial void OnTextoBusquedaChanged(string value) => AplicarFiltros();
        partial void OnFiltroTipoSeleccionadoChanged(string value) => AplicarFiltros();
        partial void OnFiltroMonedaSeleccionadaChanged(string value) => AplicarFiltros();
        partial void OnSoloConDeudaChanged(bool value) => AplicarFiltros();

        private void AplicarFiltros()
        {
            var query = _cuentasTodas.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(TextoBusqueda))
            {
                var busqueda = TextoBusqueda.Trim().ToLowerInvariant();
                query = query.Where(c =>
                    c.Id.ToString().Contains(busqueda) ||
                    c.Nombre.ToLowerInvariant().Contains(busqueda));
            }

            if (FiltroTipoSeleccionado != "Todos los Tipos")
                query = query.Where(c => c.Tipo == FiltroTipoSeleccionado);

            if (FiltroMonedaSeleccionada != "Todas las Monedas")
                query = query.Where(c => c.Saldos.Any(s => s.Moneda == FiltroMonedaSeleccionada));

            if (SoloConDeuda)
                query = query.Where(c => c.Saldos.Any(s => s.Saldo < 0));

            // Orden por sección (Efectivo, Cliente, Generales) para que los grupos de
            // CuentasAgrupadas aparezcan siempre en ese orden, no alfabético/por Id.
            Cuentas.Clear();
            foreach (var c in query.OrderBy(c => c.GrupoOrden).ThenBy(c => c.Id))
                Cuentas.Add(c);
        }

        private async void CargarDatosAsync()
        {
            try
            {
                var cuentasTask = _apiClient.ObtenerCuentasAsync();
                var monedasTask = _apiClient.ObtenerMonedasAsync();
                await Task.WhenAll(cuentasTask, monedasTask);
                var cuentasApi = cuentasTask.Result;

                MonedasFiltro = new List<string> { "Todas las Monedas" }
                    .Concat(monedasTask.Result.OrderBy(m => m.Codigo).Select(m => m.Codigo))
                    .ToList();

                // Una sola fila por cuenta (agrupada por propietario); Externo es interna contable
                foreach (var cuenta in cuentasApi.Where(c => c.Tipo != "Externo").OrderBy(c => c.Id))
                {
                    var saldos = cuenta.Saldos
                        .OrderBy(s => s.Moneda)
                        .Select(s => new SaldoInfo { Moneda = s.Moneda, Saldo = s.Saldo })
                        .ToList();

                    var resumen = saldos.Any()
                        ? string.Join("  |  ", saldos.Select(s => $"{s.Moneda}: {s.Saldo:N2}"))
                        : "Sin saldos";

                    _cuentasTodas.Add(new CuentaGrupoItem
                    {
                        Id = cuenta.Id,
                        Nombre = cuenta.Nombre,
                        Tipo = cuenta.Tipo,
                        SaldosResumen = resumen,
                        CantidadMonedas = saldos.Count,
                        Saldos = saldos
                    });
                }
                AplicarFiltros();

                CuentasCount = _cuentasTodas.Count;
            }
            catch (Exception ex)
            {
                Cuentas.Add(new CuentaGrupoItem { Nombre = $"Error: {ex.Message}" });
            }
        }
    }
}
