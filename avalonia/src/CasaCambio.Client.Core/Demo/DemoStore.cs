using CasaCambio.Shared.DTOs;

namespace SistemaCambio.Demo;

/// <summary>
/// Base de datos de la demo: todo vive en memoria del navegador, con datos ficticios que se
/// regeneran al recargar la página. Aplica las mismas reglas contables que la app real:
/// partida doble por operación, saldos de caja Efectivo nunca negativos, límites de deuda
/// para cuentas Cliente, anulación por contra-asiento, PPP y cierre de caja diario.
/// </summary>
public sealed class DemoStore
{
    public const string MonedaLocal = "ARS";

    public class MonedaRow { public int Id; public string Codigo = ""; public string Nombre = ""; public string TipoPase = "D"; public bool Activa = true; }
    public class CuentaRow
    {
        public int Id; public string Nombre = ""; public string Tipo = "Efectivo";
        public Dictionary<string, decimal> Inicial = new();
        public Dictionary<string, decimal> Limites = new();
        public decimal? LimiteDeuda;
    }
    public class OpRow
    {
        public int Id; public DateTime Fecha; public string Tipo = "";
        public string MonedaOrigen = "", MonedaDestino = "";
        public decimal MontoOrigen, MontoDestino, Cotizacion, DifArs;
        public string Obs = ""; public bool Anulada; public int? OriginalId;
    }
    public class MovRow
    {
        public int Id, OpId, CuentaId; public DateTime Fecha; public string Moneda = "";
        public decimal Debito, Credito; public string Detalle = ""; public bool Conciliado;
    }
    public class CotRow { public DateTime Dia; public string Moneda = ""; public decimal Compra, Venta; }
    public class CierreRow { public int Id; public DateTime Dia; public bool Cerrado; public string Obs = ""; }

    public List<MonedaRow> Monedas = new();
    public List<CuentaRow> Cuentas = new();
    public List<OpRow> Ops = new();
    public List<MovRow> Movs = new();
    public List<CotRow> Cotizaciones = new();
    public List<CierreRow> Cierres = new();
    public Dictionary<string, string> Config = new();
    public int NextOp = 1, NextMov = 1, NextCuenta = 10, NextMoneda = 6, NextCierre = 1, NextCot = 1;
    public readonly object Lock = new();

    public static decimal R2(decimal n) => Math.Round(n, 2, MidpointRounding.AwayFromZero);
    public static decimal R5(decimal n) => Math.Round(n, 5, MidpointRounding.AwayFromZero);

    private static string Fmt(decimal n, int dec = 2) => n.ToString("N" + dec, new System.Globalization.CultureInfo("es-AR"));

    public DemoStore() => Reset();

    // ── Consultas ──────────────────────────────────────────────
    public CuentaRow? Cuenta(int id) => Cuentas.FirstOrDefault(c => c.Id == id);

    public decimal Saldo(int cuentaId, string moneda, DateTime? hasta = null)
    {
        var c = Cuenta(cuentaId);
        if (c is null) return 0;
        c.Inicial.TryGetValue(moneda, out var t);
        foreach (var m in Movs)
            if (m.CuentaId == cuentaId && m.Moneda == moneda && (hasta is null || m.Fecha <= hasta))
                t += m.Credito - m.Debito;
        return R2(t);
    }

    public IEnumerable<string> MonedasDeCuenta(CuentaRow c)
    {
        var set = new SortedSet<string>(c.Inicial.Keys, StringComparer.Ordinal);
        foreach (var m in Movs) if (m.CuentaId == c.Id) set.Add(m.Moneda);
        return set;
    }

    public CuentaDto ToDto(CuentaRow c) => new()
    {
        Id = c.Id, Nombre = c.Nombre, Tipo = c.Tipo, LimiteDeuda = c.LimiteDeuda,
        Saldos = MonedasDeCuenta(c).Select(mon => new SaldoCuentaDto
        {
            Moneda = mon, Saldo = Saldo(c.Id, mon),
            LimiteDeudaPersonalizado = c.Limites.TryGetValue(mon, out var l) ? l : 0
        }).ToList()
    };

    public bool DiaCerrado => Cierres.Any(c => c.Dia.Date == DateTime.Today && c.Cerrado);
    public CierreRow? CierreHoy => Cierres.FirstOrDefault(c => c.Dia.Date == DateTime.Today);

    public CotRow? CotizacionHoy(string codigo) =>
        Cotizaciones.Where(c => c.Moneda == codigo && c.Dia.Date <= DateTime.Today).OrderByDescending(c => c.Dia).FirstOrDefault();

    public decimal LimiteGeneral(string moneda) =>
        Config.TryGetValue($"limite_deuda_general_{moneda}", out var v) &&
        decimal.TryParse(v, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0;

    /// <summary>Costo promedio ponderado de la divisa en cartera (compras menos ventas activas).</summary>
    public decimal Ppp(string moneda)
    {
        decimal qty = 0, cost = 0;
        foreach (var o in Ops.Where(o => !o.Anulada && o.OriginalId is null && (o.Tipo == "Compra" || o.Tipo == "Venta")).OrderBy(o => o.Fecha))
        {
            if (o.Tipo == "Compra" && o.MonedaDestino == moneda) { qty += o.MontoDestino; cost += o.MontoOrigen; }
            else if (o.Tipo == "Venta" && o.MonedaOrigen == moneda && qty > 0)
            {
                var avg = cost / qty; var sale = Math.Min(o.MontoOrigen, qty);
                qty -= sale; cost = avg * qty;
            }
        }
        return qty > 0 ? cost / qty : 0;
    }

    // ── Escritura: núcleo atómico ──────────────────────────────
    public record Mov(int CuentaId, string Moneda, decimal Debito, decimal Credito, string Detalle);

    /// <summary>Aplica todos los movimientos de una operación o los rechaza todos (mensaje de error).</summary>
    public string? Registrar(OpRow op, IList<Mov> movs, out int id, bool validarSaldos = true, bool forzar = false)
    {
        id = 0;
        if (!forzar && DiaCerrado) return "El día está cerrado. No se pueden registrar operaciones.";

        if (validarSaldos)
        {
            var delta = new Dictionary<(int, string), decimal>();
            foreach (var m in movs)
            {
                var k = (m.CuentaId, m.Moneda);
                delta[k] = delta.GetValueOrDefault(k) + m.Credito - m.Debito;
            }
            foreach (var ((cid, mon), d) in delta)
            {
                if (d >= 0) continue;
                var c = Cuenta(cid)!;
                var nuevo = R2(Saldo(cid, mon) + d);
                if (nuevo >= 0) continue;
                if (c.Tipo == "Efectivo")
                    return $"Saldo insuficiente en \"{c.Nombre}\" ({mon}).\nDisponible: {Fmt(Saldo(cid, mon))} — requerido: {Fmt(-d)}.";
                if (c.Tipo == "Cliente")
                {
                    var propio = c.Limites.GetValueOrDefault(mon);
                    var limite = propio > 0 ? propio : LimiteGeneral(mon);
                    if (limite > 0 && -nuevo > limite)
                        return $"Límite de deuda superado para \"{c.Nombre}\" en {mon}.\nDeuda resultante: {Fmt(-nuevo)} — límite: {Fmt(limite)}.";
                }
            }
        }

        id = NextOp++;
        op.Id = id;
        if (op.Fecha == default) op.Fecha = DateTime.Now;
        Ops.Add(op);
        foreach (var m in movs)
        {
            if (m.Debito == 0 && m.Credito == 0) continue;
            Movs.Add(new MovRow
            {
                Id = NextMov++, OpId = id, Fecha = op.Fecha, CuentaId = m.CuentaId, Moneda = m.Moneda,
                Debito = R2(m.Debito), Credito = R2(m.Credito),
                Detalle = string.IsNullOrEmpty(m.Detalle) ? op.Obs : m.Detalle
            });
        }
        return null;
    }

    public (bool ok, string msg) Anular(int opId)
    {
        var op = Ops.FirstOrDefault(o => o.Id == opId);
        if (op is null) return (false, "La operación no existe.");
        if (op.Anulada || op.OriginalId is not null) return (false, "La operación ya está anulada.");
        if (DiaCerrado) return (false, "El día está cerrado: no se pueden anular operaciones.");

        op.Anulada = true;
        var anul = new OpRow
        {
            Id = NextOp++, Fecha = DateTime.Now, Tipo = op.Tipo, MonedaOrigen = op.MonedaOrigen, MonedaDestino = op.MonedaDestino,
            MontoOrigen = op.MontoOrigen, MontoDestino = op.MontoDestino, Cotizacion = op.Cotizacion,
            Obs = $"Anulación de OP-{op.Id:D5}", OriginalId = op.Id
        };
        Ops.Add(anul);
        foreach (var m in Movs.Where(m => m.OpId == opId).ToList())
            Movs.Add(new MovRow
            {
                Id = NextMov++, OpId = anul.Id, Fecha = anul.Fecha, CuentaId = m.CuentaId, Moneda = m.Moneda,
                Debito = m.Credito, Credito = m.Debito, Detalle = $"Anulación op. OP-{op.Id:D5}"
            });
        return (true, "");
    }

    // ── Datos iniciales ficticios ──────────────────────────────
    public void Reset()
    {
        lock (Lock)
        {
            Monedas = new()
            {
                new() { Id = 1, Codigo = "ARS", Nombre = "Peso Argentino", TipoPase = "D" },
                new() { Id = 2, Codigo = "USD", Nombre = "Dólar Estadounidense", TipoPase = "M" },
                new() { Id = 3, Codigo = "EUR", Nombre = "Euro", TipoPase = "M" },
                new() { Id = 4, Codigo = "BRL", Nombre = "Real Brasileño", TipoPase = "D" },
                new() { Id = 5, Codigo = "UYU", Nombre = "Peso Uruguayo", TipoPase = "D" },
            };
            CuentaRow C(int id, string n, string t, Dictionary<string, decimal> ini, Dictionary<string, decimal>? lim = null) =>
                new() { Id = id, Nombre = n, Tipo = t, Inicial = ini, Limites = lim ?? new() };
            Cuentas = new()
            {
                C(1, "Caja Principal", "Efectivo", new() { ["ARS"] = 9_000_000, ["USD"] = 26_000, ["EUR"] = 5_000, ["BRL"] = 18_000 }),
                C(2, "Caja Secundaria", "Efectivo", new() { ["ARS"] = 2_500_000, ["USD"] = 9_000 }),
                C(3, "Banco Atlántico", "Banco", new() { ["ARS"] = 14_000_000, ["USD"] = 40_000 }),
                C(4, "Banco del Plata", "Banco", new() { ["USD"] = 22_000, ["EUR"] = 6_000 }),
                C(5, "Lucía Fernández", "Cliente", new() { ["ARS"] = 0, ["USD"] = 1_500 }, new() { ["USD"] = 5_000 }),
                C(6, "Estudio Contable Rivas", "Cliente", new() { ["ARS"] = 800_000 }),
                C(7, "Turismo Del Sur S.A.", "Cliente", new() { ["USD"] = 3_000, ["EUR"] = 1_000 }),
                C(8, "Mayorista Cordillera", "Proveedor", new() { ["USD"] = 12_000, ["ARS"] = 3_000_000 }),
                C(9, "Cambios Rosario (Proveedor)", "Proveedor", new() { ["USD"] = 6_000 }),
            };
            Ops = new(); Movs = new(); Cotizaciones = new(); Cierres = new();
            NextOp = 1; NextMov = 1; NextCuenta = 10; NextMoneda = 6; NextCierre = 1; NextCot = 1;
            Config = new()
            {
                ["limite_deuda_general_USD"] = "20000",
                ["limite_deuda_general_EUR"] = "15000",
                ["limite_deuda_general_BRL"] = "0",
                ["limite_deuda_general_UYU"] = "0",
                ["limite_deuda_general_ARS"] = "5000000",
            };

            var hoy = DateTime.Today;
            var rnd = new Random(20260);
            var baseCot = new Dictionary<string, (decimal c, decimal v)>
            { ["USD"] = (1185, 1218), ["EUR"] = (1290, 1342), ["BRL"] = (206, 226), ["UYU"] = (27.4m, 31.2m) };
            for (int d = 8; d >= 0; d--)
                foreach (var (mon, (c, v)) in baseCot)
                {
                    var drift = 1 + (decimal)(rnd.NextDouble() - 0.5) * 0.012m;
                    var dec = mon == "UYU" ? 3 : 2;
                    Cotizaciones.Add(new CotRow { Dia = hoy.AddDays(-d), Moneda = mon, Compra = Math.Round(c * drift, dec), Venta = Math.Round(v * drift, dec) });
                }

            var rand = new Random(777);
            string[] divisas = { "USD", "USD", "USD", "EUR", "BRL" };
            var montos = new Dictionary<string, decimal[]>
            { ["USD"] = new decimal[] { 300, 500, 800, 1200, 2000, 2500 }, ["EUR"] = new decimal[] { 200, 400, 600, 1000 }, ["BRL"] = new decimal[] { 1500, 3000, 5000 } };
            int[] contras = { 1, 1, 1, 2, 3, 4, 5, 7 };

            for (int d = 7; d >= 0; d--)
            {
                int nOps = d == 0 ? 4 : 3 + rand.Next(2);
                for (int k = 0; k < nOps; k++)
                {
                    var fecha = hoy.AddDays(-d).AddHours(9 + k * 2 + rand.Next(2)).AddMinutes(rand.Next(59));
                    if (d == 0) fecha = hoy.AddMinutes(20 + k * 15);
                    var mon = divisas[rand.Next(divisas.Length)];
                    var monto = montos[mon][rand.Next(montos[mon].Length)];
                    var cot = Cotizaciones.First(c => c.Dia.Date == fecha.Date && c.Moneda == mon);
                    bool esCompra = rand.NextDouble() < 0.55;
                    var cotiz = esCompra ? cot.Compra : cot.Venta;
                    int contra = contras[rand.Next(contras.Length)];
                    var pesos = R2(monto * cotiz);
                    var det = $"{(esCompra ? "Compra" : "Venta")} {Fmt(monto)} {mon} @ {Fmt(cotiz, 5)}";
                    var op = new OpRow
                    {
                        Fecha = fecha, Tipo = esCompra ? "Compra" : "Venta",
                        MonedaOrigen = esCompra ? MonedaLocal : mon, MonedaDestino = esCompra ? mon : MonedaLocal,
                        MontoOrigen = esCompra ? pesos : monto, MontoDestino = esCompra ? monto : pesos,
                        Cotizacion = cotiz, Obs = esCompra ? "Compra de divisa" : "Venta de divisa"
                    };
                    var movs = esCompra
                        ? new List<Mov> { new(1, MonedaLocal, pesos, 0, det), new(contra, mon, 0, monto, det) }
                        : new List<Mov> { new(contra, mon, monto, 0, det), new(1, MonedaLocal, 0, pesos, det) };
                    Registrar(op, movs, out _, forzar: true);
                }
            }
            foreach (var (cc, cd, mon, monto, d) in new (int, int, string, decimal, int)[]
                { (5, 6, "ARS", 120_000, 3), (7, 8, "USD", 800, 2), (3, 4, "USD", 5_000, 1) })
            {
                var op = new OpRow
                {
                    Fecha = hoy.AddDays(-d).AddHours(16).AddMinutes(10), Tipo = "Crédito/Débito", MonedaOrigen = mon, MonedaDestino = mon,
                    MontoOrigen = monto, MontoDestino = monto, Cotizacion = 1, Obs = "Transferencia entre cuentas"
                };
                Registrar(op, new List<Mov> { new(cc, mon, 0, monto, op.Obs), new(cd, mon, monto, 0, op.Obs) }, out _, validarSaldos: false, forzar: true);
            }
            var corte = hoy.AddDays(-2);
            foreach (var m in Movs) if (m.Fecha < corte) m.Conciliado = true;
        }
    }
}
