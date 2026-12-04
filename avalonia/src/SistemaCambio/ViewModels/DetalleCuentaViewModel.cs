using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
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
    public partial class DetalleCuentaViewModel : ViewModelBase
    {
        private readonly ICasaCambioApiClient _apiClient;
        private readonly int _cuentaId;
        private readonly IDialogService _dialogService;

        // null = sin filtro de fecha activo (la grilla muestra los últimos 200 y el
        // export trae todo el historial); no-null = resultado del filtro por fecha,
        // reutilizado tal cual tanto para la grilla como para el export. El filtro de
        // moneda es ortogonal a este: se aplica siempre encima, en pantalla y al exportar.
        private List<MovimientoDto>? _movimientosFiltrados;

        // Saldo acumulado real de la cuenta por movimiento, calculado sobre el historial
        // completo de la moneda seleccionada (sin límite de fecha) — así el valor de cada
        // fila es el saldo real de la cuenta en ese punto, no un total que arranca de 0
        // cuando hay un filtro de fecha activo. null = sin moneda específica seleccionada
        // ("Todas"), la columna queda vacía.
        private Dictionary<int, decimal>? _saldoCorridoPorMovimientoId;

        // Historial completo de la cuenta (sin filtro de fecha), para calcular el saldo
        // corrido. Se pide una sola vez y se reutiliza en cada cambio de fecha o de moneda —
        // como el estado por defecto de la pantalla ya arranca con un filtro de fecha activo
        // (último mes), sin este caché cada cambio de moneda dispararía un pedido nuevo al
        // servidor por el historial completo, aunque no haya cambiado nada del lado del rango
        // de fechas. Se mantiene sincronizado en OnMovimientoConciliadoCambiado (ver ahí).
        private List<MovimientoDto>? _historialCompletoCache;

        [ObservableProperty] private string _nombreCuenta = "Nombre de la Cuenta";
        [ObservableProperty] private string _tipoCuenta = "Tipo";
        [ObservableProperty] private bool _sinPendientes;
        [ObservableProperty] private bool _sinConciliados;
        [ObservableProperty] private string _descripcionPeriodoTotales = "Totales del último mes";
        [ObservableProperty] private DateTimeOffset? _fechaDesde;
        [ObservableProperty] private DateTimeOffset? _fechaHasta;

        [ObservableProperty] private List<FiltroItem<string>> _monedasFiltro = new();
        [ObservableProperty] private FiltroItem<string>? _monedaSeleccionada;

        public ObservableCollection<DetalleSaldoItem> Saldos { get; } = new();
        public ObservableCollection<MovimientoDisplay> MovimientosPendientes { get; } = new();
        public ObservableCollection<MovimientoDisplay> MovimientosConciliados { get; } = new();
        public ObservableCollection<TotalPeriodoItem> TotalesPeriodoConciliados { get; } = new();
        public ObservableCollection<TotalPeriodoItem> TotalesPeriodoPendientes { get; } = new();

        public ICommand FiltrarCommand { get; }
        public ICommand LimpiarFiltroCommand { get; }
        public ICommand FiltrarPorMonedaCommand { get; }

        public event Action? SolicitarCierre;

        public DetalleCuentaViewModel(ICasaCambioApiClient apiClient, int cuentaId, IDialogService dialogService)
        {
            _apiClient = apiClient;
            _cuentaId = cuentaId;
            _dialogService = dialogService;

            FiltrarCommand = new AsyncRelayCommand(FiltrarAsync);
            LimpiarFiltroCommand = new AsyncRelayCommand(LimpiarFiltroAsync);
            FiltrarPorMonedaCommand = new AsyncRelayCommand<string>(FiltrarPorMonedaAsync);

            _ = CargarDatosAsync();
        }

        private async Task CargarDatosAsync()
        {
            try
            {
                var cuentas = await _apiClient.ObtenerCuentasAsync();
                var cuenta = cuentas.FirstOrDefault(c => c.Id == _cuentaId);

                if (cuenta == null)
                {
                    await _dialogService.MensajeAsync("Cuenta no encontrada", "No se pudo encontrar la cuenta solicitada.");
                    SolicitarCierre?.Invoke();
                    return;
                }

                NombreCuenta = cuenta.Nombre;
                TipoCuenta = cuenta.Tipo;

                // La moneda ya no se distingue por un color rotativo por cuenta — todas quedan
                // neutras (ver DetalleCuentaWindow.axaml) y el color que importa es el del saldo
                // según su signo, para que una deuda salte a la vista en rojo sin importar la moneda.
                foreach (var saldo in cuenta.Saldos.OrderBy(s => s.Moneda))
                {
                    Saldos.Add(new DetalleSaldoItem
                    {
                        Moneda = saldo.Moneda,
                        SaldoFormatted = SaldoFormatoHelper.Formatear(saldo.Saldo),
                        ColorHex = SaldoFormatoHelper.ColorPorSigno(saldo.Saldo)
                    });
                }

                var monedasFiltro = new List<FiltroItem<string>> { new() { Nombre = "Todas", Valor = "" } };
                foreach (var s in Saldos)
                    monedasFiltro.Add(new FiltroItem<string> { Nombre = s.Moneda, Valor = s.Moneda });
                MonedasFiltro = monedasFiltro;
                MonedaSeleccionada = MonedasFiltro[0];

                await AplicarUltimoMesAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("CargarDatosAsync", ex);
                await _dialogService.MensajeAsync("Error al cargar detalle de cuenta", ex.Message);
                SolicitarCierre?.Invoke();
            }
        }

        // Filtro de moneda: ortogonal al de fecha, se aplica siempre sobre lo que sea
        // que ya se haya traído (últimos 200 o historial completo filtrado por fecha).
        private IEnumerable<MovimientoDto> AplicarFiltroMoneda(IEnumerable<MovimientoDto> items)
        {
            var moneda = MonedaSeleccionada?.Valor;
            return string.IsNullOrEmpty(moneda) ? items : items.Where(m => m.Moneda == moneda);
        }

        private void PoblarMovimientos(IEnumerable<MovimientoDto> items)
        {
            foreach (var anterior in MovimientosPendientes.Concat(MovimientosConciliados))
                anterior.ConciliadoCambiado -= OnMovimientoConciliadoCambiado;
            MovimientosPendientes.Clear();
            MovimientosConciliados.Clear();

            var filtrados = AplicarFiltroMoneda(items).ToList();
            foreach (var m in filtrados)
            {
                var item = new MovimientoDisplay
                {
                    Id = m.Id,
                    Fecha = m.Fecha,
                    CodigoOperacion = $"OP-{m.OperacionId:D5}",
                    Detalle = string.IsNullOrWhiteSpace(m.Observaciones) ? m.TipoOperacion : m.Observaciones,
                    Moneda = m.Moneda,
                    Debito = m.Monto < 0 ? Math.Abs(m.Monto) : 0,
                    Credito = m.Monto > 0 ? m.Monto : 0,
                    Conciliado = m.Conciliado,
                    SaldoCorrido = _saldoCorridoPorMovimientoId != null && _saldoCorridoPorMovimientoId.TryGetValue(m.Id, out var saldo)
                        ? saldo.ToString("N2")
                        : null
                };
                item.ConciliadoCambiado += OnMovimientoConciliadoCambiado;
                (item.Conciliado ? MovimientosConciliados : MovimientosPendientes).Add(item);
            }
            SinPendientes = MovimientosPendientes.Count == 0;
            SinConciliados = MovimientosConciliados.Count == 0;
            RecalcularTotalesPeriodo();
        }

        private void RecalcularTotalesPeriodo()
        {
            PoblarTotalesPorMoneda(TotalesPeriodoConciliados, MovimientosConciliados);
            PoblarTotalesPorMoneda(TotalesPeriodoPendientes, MovimientosPendientes);
        }

        private static void PoblarTotalesPorMoneda(ObservableCollection<TotalPeriodoItem> destino, IEnumerable<MovimientoDisplay> items)
        {
            destino.Clear();
            foreach (var grupo in items.GroupBy(m => m.Moneda).OrderBy(g => g.Key))
            {
                destino.Add(new TotalPeriodoItem
                {
                    Moneda = grupo.Key,
                    TotalDebeFormatted = grupo.Sum(m => m.Debito).ToString("N2"),
                    TotalHaberFormatted = grupo.Sum(m => m.Credito).ToString("N2")
                });
            }
        }

        // ── Conciliación ───────────────────────────────────────────────
        // El checkbox actualiza la UI al toque (optimista) y persiste en el servidor;
        // si el guardado se confirma, la fila se muda de lista (Pendientes ↔
        // Conciliados); si falla, se revierte sin volver a disparar una llamada en cadena.

        private async void OnMovimientoConciliadoCambiado(MovimientoDisplay item)
        {
            bool nuevoValor = item.Conciliado;
            try
            {
                await _apiClient.ConciliarMovimientoAsync(item.Id, nuevoValor);
                // FiltrarPorMonedaAsync ya no vuelve a pedir _movimientosFiltrados al servidor
                // (ver ahí) — si no se actualiza acá también, un cambio de moneda después de
                // conciliar mostraría el estado viejo, tomado del DTO desactualizado.
                var dtoFiltrado = _movimientosFiltrados?.FirstOrDefault(m => m.Id == item.Id);
                if (dtoFiltrado != null) dtoFiltrado.Conciliado = nuevoValor;
                var dtoHistorial = _historialCompletoCache?.FirstOrDefault(m => m.Id == item.Id);
                if (dtoHistorial != null) dtoHistorial.Conciliado = nuevoValor;
                if (nuevoValor)
                {
                    MovimientosPendientes.Remove(item);
                    if (!MovimientosConciliados.Contains(item)) MovimientosConciliados.Add(item);
                }
                else
                {
                    MovimientosConciliados.Remove(item);
                    if (!MovimientosPendientes.Contains(item)) MovimientosPendientes.Add(item);
                }
                SinPendientes = MovimientosPendientes.Count == 0;
                SinConciliados = MovimientosConciliados.Count == 0;
                RecalcularTotalesPeriodo();
            }
            catch (Exception ex)
            {
                NotificationService.Error("Error al conciliar", ex.Message);
                item.RevertirConciliado(!nuevoValor);
            }
        }

        // ── Filtros (fecha + moneda) ─────────────────────────────────────

        private async Task FiltrarAsync()
        {
            if (FechaHasta.HasValue && FechaDesde.HasValue && FechaHasta.Value.Date < FechaDesde.Value.Date)
            {
                NotificationService.Warning("Rango inválido", "La fecha 'Hasta' no puede ser anterior a 'Desde'.");
                return;
            }
            try
            {
                // Las fechas viajan como UTC.
                DateTime? desde = FechaDesde.HasValue ? DateTime.SpecifyKind(FechaDesde.Value.DateTime, DateTimeKind.Utc) : null;
                DateTime? hasta = FechaHasta.HasValue ? DateTime.SpecifyKind(FechaHasta.Value.DateTime.AddDays(1), DateTimeKind.Utc) : null;
                DescripcionPeriodoTotales = (FechaDesde.HasValue || FechaHasta.HasValue)
                    ? $"Totales del período: {(FechaDesde?.ToString("dd/MM/yyyy") ?? "inicio")} - {(FechaHasta?.ToString("dd/MM/yyyy") ?? "hoy")}"
                    : "Totales del historial completo";
                // Sin filtro de fecha, lo que hay que mostrar ES el historial completo — se pide
                // vía el mismo caché que usa el saldo corrido, en vez de buscarlo de nuevo.
                _movimientosFiltrados = desde == null && hasta == null
                    ? await ObtenerHistorialCompletoAsync()
                    : await ObtenerTodosLosMovimientosAsync(desde, hasta);
                await RecalcularSaldoCorridoAsync();
                PoblarMovimientos(_movimientosFiltrados);
            }
            catch (Exception ex) { NotificationService.Error("Error al filtrar", ex.Message); }
        }

        // Estado por defecto de la pantalla: el último mes, no "sin filtro". Se usa tanto al
        // abrir la ventana como al limpiar filtros — el último mes ya no es un filtro más que
        // se pueda "limpiar" a otra cosa, es el punto de partida. Si el usuario quiere ver más
        // o un rango específico, usa FechaDesde/FechaHasta y Filtrar como ya podía hacerlo.
        private async Task AplicarUltimoMesAsync()
        {
            FechaDesde = DateTimeOffset.Now.AddMonths(-1);
            FechaHasta = DateTimeOffset.Now;
            await FiltrarAsync();
        }

        private async Task LimpiarFiltroAsync()
        {
            MonedaSeleccionada = MonedasFiltro.FirstOrDefault();
            _movimientosFiltrados = null;
            _saldoCorridoPorMovimientoId = null;
            await AplicarUltimoMesAsync(); // ya reporta sus propios errores (NotificationService.Error("Error al filtrar", ...))
        }

        // Click en una tarjeta de "Saldos Actuales": mismo efecto que elegir esa moneda en el
        // combo de filtro. A diferencia de Filtrar, esto NO vuelve a pedir el período al
        // servidor — el rango de fechas no cambió, solo cambió qué moneda se muestra, y eso se
        // aplica del lado del cliente (AplicarFiltroMoneda dentro de PoblarMovimientos) sobre
        // lo que ya está en _movimientosFiltrados.
        private async Task FiltrarPorMonedaAsync(string? moneda)
        {
            if (string.IsNullOrEmpty(moneda)) return;
            var match = MonedasFiltro.FirstOrDefault(f => f.Valor == moneda);
            if (match == null) return;
            MonedaSeleccionada = match;
            try
            {
                await RecalcularSaldoCorridoAsync();
                PoblarMovimientos(_movimientosFiltrados ?? await ObtenerHistorialCompletoAsync());
            }
            catch (Exception ex) { NotificationService.Error("Error al filtrar", ex.Message); }
        }

        // ── Exportación (PDF/CSV) ─────────────────────────────────────
        // StorageProvider/TopLevel viven en la Window, así que el VM solo arma
        // el contenido; el code-behind se ocupa del diálogo de guardado. Respeta
        // los mismos filtros de fecha y moneda que están activos en pantalla.

        private async Task<List<MovimientoDto>> ObtenerTodosLosMovimientosAsync(DateTime? desde = null, DateTime? hasta = null)
        {
            var todos = new List<MovimientoDto>();
            int page = 1;
            const int pageSize = 200;
            while (true)
            {
                var pagina = await _apiClient.ObtenerMovimientosCuentaAsync(_cuentaId, desde, hasta, page, pageSize);
                todos.AddRange(pagina.Items);
                if (pagina.Items.Count < pageSize) break;
                page++;
            }
            // Defensa contra duplicados: si dos movimientos comparten timestamp exacto, o uno
            // nuevo se inserta entre el fetch de una página y la siguiente, la falta de un
            // criterio de desempate estable en el ORDER BY del servidor puede devolver la misma
            // fila dos veces. DistinctBy por Id la deduplica antes de acumular el saldo corrido.
            todos = todos.DistinctBy(m => m.Id).ToList();
            // El servidor devuelve más reciente primero; un estado de cuenta se lee cronológicamente.
            todos.Reverse();
            return todos;
        }

        // El historial completo (sin filtro de fecha) solo se pide la primera vez que hace
        // falta — para el saldo corrido, o para "sin filtro de fecha" en Filtrar/exportar — y
        // de ahí en más se reutiliza. Los montos y monedas de un movimiento no cambian nunca
        // desde esta pantalla (conciliar solo toca el flag Conciliado, que este caché mantiene
        // sincronizado — ver OnMovimientoConciliadoCambiado), así que no hace falta invalidarlo.
        private async Task<List<MovimientoDto>> ObtenerHistorialCompletoAsync()
            => _historialCompletoCache ??= await ObtenerTodosLosMovimientosAsync();

        private async Task RecalcularSaldoCorridoAsync()
        {
            var moneda = MonedaSeleccionada?.Valor;
            if (string.IsNullOrEmpty(moneda))
            {
                _saldoCorridoPorMovimientoId = null;
                return;
            }
            var historialCompleto = await ObtenerHistorialCompletoAsync();
            decimal acumulado = 0;
            var mapa = new Dictionary<int, decimal>();
            foreach (var m in historialCompleto.Where(x => x.Moneda == moneda))
            {
                acumulado += m.Monto;
                mapa[m.Id] = acumulado;
            }
            _saldoCorridoPorMovimientoId = mapa;
        }

        public async Task<string> GenerarCsvEstadoCuentaAsync()
        {
            var movimientos = AplicarFiltroMoneda(_movimientosFiltrados ?? await ObtenerTodosLosMovimientosAsync()).ToList();
            return GenerarCsvEstadoCuenta(movimientos);
        }

        public async Task<byte[]> GenerarPdfEstadoCuentaAsync()
        {
            throw new NotSupportedException("La exportación a PDF no está disponible en la demo web (la exportación CSV sí funciona).");
        }

        private string GenerarCsvEstadoCuenta(List<MovimientoDto> movimientos)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Cuenta,{CsvHelper.Campo(NombreCuenta)}");
            sb.AppendLine($"Tipo,{CsvHelper.Campo(TipoCuenta)}");
            sb.AppendLine();
            sb.AppendLine("Saldos Actuales");
            sb.AppendLine("Moneda,Saldo");
            foreach (var s in Saldos)
                sb.AppendLine($"{s.Moneda},{s.SaldoFormatted}");
            sb.AppendLine();
            sb.AppendLine("Movimientos");
            sb.AppendLine("Fecha,Codigo Operacion,Detalle,Moneda,Debe,Haber,Conciliado");
            foreach (var m in movimientos)
            {
                var detalle = string.IsNullOrWhiteSpace(m.Observaciones) ? m.TipoOperacion : $"{m.TipoOperacion} - {m.Observaciones}";
                decimal debe = m.Monto < 0 ? Math.Abs(m.Monto) : 0;
                decimal haber = m.Monto > 0 ? m.Monto : 0;
                sb.AppendLine($"{m.Fecha:yyyy-MM-dd HH:mm},OP-{m.OperacionId:D5},{CsvHelper.Campo(detalle)},{CsvHelper.Campo(m.Moneda)},{debe:0.00},{haber:0.00},{(m.Conciliado ? "Si" : "No")}");
            }
            return sb.ToString();
        }


    }

    public partial class MovimientoDisplay : ObservableObject
    {
        private bool _sincronizando;

        public int Id { get; set; }
        public DateTime Fecha { get; set; }
        public string CodigoOperacion { get; set; } = "";
        public string Detalle { get; set; } = "";
        public string Moneda { get; set; } = "";
        public decimal Debito { get; set; }
        public decimal Credito { get; set; }
        public string DebitoFormatted => Debito > 0 ? Debito.ToString("N2") : "";
        public string CreditoFormatted => Credito > 0 ? Credito.ToString("N2") : "";
        public string? SaldoCorrido { get; set; }

        [ObservableProperty] private bool _conciliado;

        public event Action<MovimientoDisplay>? ConciliadoCambiado;

        partial void OnConciliadoChanged(bool value)
        {
            if (_sincronizando) return;
            ConciliadoCambiado?.Invoke(this);
        }

        public void RevertirConciliado(bool valorOriginal)
        {
            _sincronizando = true;
            Conciliado = valorOriginal;
            _sincronizando = false;
        }
    }

    public class DetalleSaldoItem
    {
        public string Moneda { get; set; } = "";
        public string SaldoFormatted { get; set; } = "";
        public string ColorHex { get; set; } = "";
    }

    public class TotalPeriodoItem
    {
        public string Moneda { get; set; } = "";
        public string TotalDebeFormatted { get; set; } = "";
        public string TotalHaberFormatted { get; set; } = "";
    }
}
