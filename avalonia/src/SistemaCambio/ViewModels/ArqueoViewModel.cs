using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CasaCambio.Shared.Requests;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SistemaCambio.ApiClient;
using SistemaCambio.Services;

namespace SistemaCambio.ViewModels
{
    public partial class ArqueoViewModel : ViewModelBase
    {
        private readonly ICasaCambioApiClient _apiClient;

        [ObservableProperty] private ObservableCollection<ArqueoItemViewModel> _items = new();
        [ObservableProperty] private bool _diaCerrado;

        public ICommand AceptarCommand { get; }

        public event Action? SolicitarCierre;

        public ArqueoViewModel(ICasaCambioApiClient apiClient)
        {
            _apiClient = apiClient;
            AceptarCommand = new AsyncRelayCommand(AceptarAsync);
            _ = CargarDatosAsync();
            _ = VerificarDiaCerradoAsync();
        }

        private async Task VerificarDiaCerradoAsync()
        {
            try
            {
                DiaCerrado = await _apiClient.ObtenerEstadoDiaCerradoAsync();
                if (DiaCerrado)
                {
                    NotificationService.Warning("Día cerrado", "El día ya está cerrado — el arqueo no se va a poder confirmar.");
                }
            }
            catch (Exception ex) { AppLogger.Warn("VerificarDiaCerradoAsync", ex); }
        }

        private async Task CargarDatosAsync()
        {
            try
            {
                var nuevosItems = new ObservableCollection<ArqueoItemViewModel>();
                var cuentasTask = _apiClient.ObtenerCuentasAsync();
                var monedasTask = _apiClient.ObtenerMonedasAsync();
                await Task.WhenAll(cuentasTask, monedasTask);

                var cajas = cuentasTask.Result.Where(c => c.Tipo == "Efectivo").ToList();
                var catalogoMonedas = monedasTask.Result;   // ya filtradas por Activa en el server

                // Indexar los saldos de caja por moneda una sola vez (lado opcional del left join)
                var saldosPorMoneda = cajas
                    .SelectMany(c => c.Saldos.Select(s => new { Cuenta = c, s.Moneda, s.Saldo }))
                    .GroupBy(x => x.Moneda)
                    .ToDictionary(g => g.Key, g => g.ToList());

                // Recorrer TODAS las monedas activas del catálogo, no solo las que tienen saldo.
                // Una moneda sin saldo en caja igual aparece con Saldo/Arqueo/Diferencia en 0,00.
                foreach (var moneda in catalogoMonedas.OrderBy(m => m.Codigo))
                {
                    saldosPorMoneda.TryGetValue(moneda.Codigo, out var entradas);
                    decimal saldoSistema = entradas?.Sum(x => x.Saldo) ?? 0m;
                    var cajasMoneda = entradas?.Select(x => (x.Cuenta.Id, x.Saldo)).ToList()
                                      ?? new List<(int, decimal)>();

                    nuevosItems.Add(new ArqueoItemViewModel
                    {
                        CodigoMoneda = moneda.Codigo,
                        NombreMoneda = moneda.Nombre,
                        SaldoSistema = saldoSistema,
                        ArqueoFisico = saldoSistema,
                        Cajas = cajasMoneda
                    });
                }

                Items = nuevosItems;
            }
            catch (Exception ex) { NotificationService.Error("Error al cargar datos", ex.Message); }
        }

        private async Task AceptarAsync()
        {
            var itemsConDiferencia = Items.Where(i => i.Diferencia != 0).ToList();

            var itemsSinCaja = itemsConDiferencia.Where(i => i.Cajas.Count == 0).ToList();
            if (itemsSinCaja.Count > 0)
            {
                var monedas = string.Join(", ", itemsSinCaja.Select(i => i.CodigoMoneda));
                NotificationService.Warning("Sin cuenta de caja",
                    $"Hay diferencia contada en {monedas} pero ninguna cuenta Efectivo en esa moneda — ese ajuste no se va a guardar.");
            }

            var itemsAAjustar = itemsConDiferencia.Where(i => i.Cajas.Count > 0).ToList();
            if (itemsAAjustar.Count == 0)
            {
                NotificationService.Success("Arqueo completado", "Sin diferencias — caja cuadra perfectamente.");
                SolicitarCierre?.Invoke();
                return;
            }

            // Aviso (no bloqueante) si el saldo cambió desde que se abrió la pantalla — el server
            // sigue siendo la autoridad real; esto es solo para que el cajero no confirme a ciegas
            // si alguien hizo una operación mientras contaba.
            try
            {
                var cuentasActuales = await _apiClient.ObtenerCuentasAsync();
                var saldosActuales = cuentasActuales
                    .SelectMany(c => c.Saldos.Select(s => new { CuentaId = c.Id, s.Moneda, s.Saldo }))
                    .ToDictionary(x => (x.CuentaId, x.Moneda), x => x.Saldo);

                var monedasQueCambiaron = itemsAAjustar
                    .Where(item => item.Cajas.Any(c =>
                        saldosActuales.TryGetValue((c.CuentaId, item.CodigoMoneda), out var saldoActual) && saldoActual != c.Saldo))
                    .Select(item => item.CodigoMoneda)
                    .ToList();

                if (monedasQueCambiaron.Count > 0)
                {
                    NotificationService.Warning("Saldo desactualizado",
                        $"El saldo de {string.Join(", ", monedasQueCambiaron)} cambió desde que se abrió esta pantalla — revisá antes de confirmar.");
                }
            }
            catch (Exception ex) { AppLogger.Warn("AceptarAsync.VerificarSaldoActual", ex); }

            var requests = itemsAAjustar.Select(item =>
            {
                var primeraCaja = item.Cajas.First();
                decimal nuevoSaldoPrimera = primeraCaja.Saldo + item.Diferencia;
                return new CrearArqueoRequest
                {
                    CuentaId = primeraCaja.CuentaId,
                    Moneda = item.CodigoMoneda,
                    SaldoArqueo = nuevoSaldoPrimera,
                    Observaciones = item.Diferencia > 0 ? "Sobrante de caja" : "Faltante de caja"
                };
            }).ToList();

            try
            {
                await _apiClient.RealizarArqueoMultipleAsync(requests);
            }
            catch (Exception ex)
            {
                NotificationService.Error("Error al realizar el arqueo", ex.Message);
                return;
            }

            decimal totalDiferencia = itemsAAjustar.Sum(i => i.Diferencia);
            if (totalDiferencia > 0)
                NotificationService.Warning("Arqueo completado", $"Sobrante: ${totalDiferencia:N2} ({itemsAAjustar.Count} ajuste(s))");
            else if (totalDiferencia < 0)
                NotificationService.Warning("Arqueo completado", $"Faltante: ${Math.Abs(totalDiferencia):N2} ({itemsAAjustar.Count} ajuste(s))");
            else
                NotificationService.Success("Arqueo completado", $"{itemsAAjustar.Count} ajuste(s) realizado(s)");
            SolicitarCierre?.Invoke();
        }
    }
}
