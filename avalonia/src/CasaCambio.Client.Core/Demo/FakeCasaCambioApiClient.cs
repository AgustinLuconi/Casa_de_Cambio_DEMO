using CasaCambio.Shared.DTOs;
using CasaCambio.Shared.Requests;
using CasaCambio.Shared.Responses;
using SistemaCambio.ApiClient;

namespace SistemaCambio.Demo;

/// <summary>
/// Implementación en memoria de <see cref="ICasaCambioApiClient"/> para la demo (sin servidor).
/// No hace ninguna llamada de red: delega todo en <see cref="DemoStore"/>. Acepta cualquier
/// credencial y mantiene las reglas contables de la aplicación real.
/// </summary>
public sealed class FakeCasaCambioApiClient : ICasaCambioApiClient
{
    private readonly DemoStore _db;
    private readonly AuthTokenStore _tokens;

    public event Action? OnSessionExpired { add { } remove { } }

    public FakeCasaCambioApiClient(DemoStore db, AuthTokenStore tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    // Respuesta inmediata (sin red). Las ventanas sincronizan su estado inicial al suscribirse al ViewModel.
    private static Task<T> Ok<T>(T v) => Task.FromResult(v);

    // ── Auth ───────────────────────────────────────────────────
    public Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var usuario = string.IsNullOrWhiteSpace(request.Username) ? "demo" : request.Username.Trim();
        var auth = new AuthResponse
        {
            Token = "demo-token", RefreshToken = "demo-refresh", ExpiresAt = DateTime.UtcNow.AddHours(12),
            Username = usuario, Rol = "Administrador"
        };
        _tokens.SetTokens(auth);
        return Ok(auth);
    }
    public Task<AuthResponse?> RefreshTokenAsync(string refreshToken) => Ok<AuthResponse?>(null);
    public Task LogoutAsync() { _tokens.Clear(); return Task.CompletedTask; }
    public Task<bool> HealthCheckAsync() => Ok(true);
    public Task<RegisterResponse> RegistrarUsuarioAsync(RegisterRequest request) =>
        Ok(new RegisterResponse { Exitoso = true, Mensaje = "Demo: cuenta creada. Podés ingresar con cualquier usuario y contraseña." });
    public Task<bool> RecuperarPasswordAsync(RecuperarPasswordRequest request) => Ok(true);
    public Task<UsuarioPerfilDto?> ObtenerPerfilAsync() => Ok<UsuarioPerfilDto?>(new UsuarioPerfilDto
    {
        Id = 1, Username = _tokens.Username ?? "demo", NombreCompleto = "Usuario Demo", Email = "demo@ejemplo.com",
        Rol = "Administrador", EmailConfirmado = true, FechaCreacion = DateTime.Today.AddMonths(-3)
    });
    public Task<bool> ActualizarPerfilAsync(ActualizarPerfilRequest request) => Ok(true);
    public Task<bool> CambiarPasswordAsync(CambiarPasswordRequest request) => Ok(true);
    public Task<RegisterResponse> ReenviarConfirmacionAsync() => Ok(new RegisterResponse { Exitoso = true, Mensaje = "Demo: no se envían correos." });
    public Task<RegisterResponse> ReenviarConfirmacionPublicoAsync(string email) => ReenviarConfirmacionAsync();
    public Task<RegisterResponse> ResetearPasswordAsync(ResetearPasswordRequest request) =>
        Ok(new RegisterResponse { Exitoso = true, Mensaje = "Demo: contraseña restablecida." });

    // ── Operaciones ────────────────────────────────────────────
    private OperacionResponse CrearSimple(string tipo, CrearOperacionRequest r)
    {
        lock (_db.Lock)
        {
            var det = $"{tipo} {r.MontoDestino:N2} @ {r.Cotizacion:N5}";
            var op = new DemoStore.OpRow
            {
                Fecha = DateTime.Now, Tipo = tipo, MonedaOrigen = r.MonedaOrigen, MonedaDestino = r.MonedaDestino,
                MontoOrigen = r.MontoOrigen, MontoDestino = r.MontoDestino, Cotizacion = r.Cotizacion,
                Obs = string.IsNullOrWhiteSpace(r.Observaciones) ? $"{tipo} de divisa" : r.Observaciones
            };
            var err = _db.Registrar(op, new[]
            {
                new DemoStore.Mov(r.CuentaOrigenId, r.MonedaOrigen, r.MontoOrigen, 0, det),
                new DemoStore.Mov(r.CuentaDestinoId, r.MonedaDestino, 0, r.MontoDestino, det),
            }, out var id);
            return err is null ? OperacionResponse.Success(id) : OperacionResponse.Error(err);
        }
    }
    public Task<OperacionResponse> CrearCompraAsync(CrearOperacionRequest request) => Ok(CrearSimple("Compra", request));
    public Task<OperacionResponse> CrearVentaAsync(CrearOperacionRequest request) => Ok(CrearSimple("Venta", request));

    public Task<OperacionResponse> CrearCreditoDebitoAsync(CrearCreditoDebitoRequest r)
    {
        lock (_db.Lock)
        {
            var obs = string.IsNullOrWhiteSpace(r.Observaciones) ? "Transferencia entre cuentas" : r.Observaciones;
            var op = new DemoStore.OpRow
            {
                Fecha = DateTime.Now, Tipo = "Crédito/Débito", MonedaOrigen = r.MonedaDebito, MonedaDestino = r.MonedaCredito,
                MontoOrigen = r.MontoDebito, MontoDestino = r.MontoCredito, Cotizacion = r.Cotizacion, Obs = obs
            };
            var err = _db.Registrar(op, new[]
            {
                new DemoStore.Mov(r.CuentaCreditoId, r.MonedaCredito, 0, r.MontoCredito, obs),
                new DemoStore.Mov(r.CuentaDebitoId, r.MonedaDebito, r.MontoDebito, 0, obs),
            }, out var id);
            return Ok(err is null ? OperacionResponse.Success(id) : OperacionResponse.Error(err));
        }
    }

    public Task<OperacionResponse> CrearInterbancarioAsync(CrearInterbancarioRequest request) =>
        Ok(OperacionResponse.Error("Operación no disponible en la demo."));

    public Task<ArbitrajeResponse> CrearArbitrajeAsync(CrearArbitrajeRequest r)
    {
        lock (_db.Lock)
        {
            // Atómico: si la segunda pata falla se descartan los cambios de la primera.
            int ops = _db.Ops.Count, movs = _db.Movs.Count, nOp = _db.NextOp, nMov = _db.NextMov;
            void Revertir()
            {
                _db.Ops.RemoveRange(ops, _db.Ops.Count - ops);
                _db.Movs.RemoveRange(movs, _db.Movs.Count - movs);
                _db.NextOp = nOp; _db.NextMov = nMov;
            }

            var opC = new DemoStore.OpRow
            {
                Fecha = DateTime.Now, Tipo = "Compra", MonedaOrigen = DemoStore.MonedaLocal, MonedaDestino = r.MonedaCompra,
                MontoOrigen = r.PesosCompra, MontoDestino = r.MontoExtranjeroCompra, Cotizacion = r.CotizacionCompra,
                Obs = string.IsNullOrWhiteSpace(r.Observaciones) ? "Compra (arbitraje)" : r.Observaciones
            };
            var e1 = _db.Registrar(opC, new[]
            {
                new DemoStore.Mov(r.CuentaPesosId, DemoStore.MonedaLocal, r.PesosCompra, 0, "Compra (arbitraje)"),
                new DemoStore.Mov(r.CuentaAcreditaCompraId, r.MonedaCompra, 0, r.MontoExtranjeroCompra, "Compra (arbitraje)"),
            }, out var idC);
            if (e1 is not null) { Revertir(); return Ok(ArbitrajeResponse.Error(e1)); }

            var opV = new DemoStore.OpRow
            {
                Fecha = DateTime.Now, Tipo = "Venta", MonedaOrigen = r.MonedaVenta, MonedaDestino = DemoStore.MonedaLocal,
                MontoOrigen = r.MontoExtranjeroVenta, MontoDestino = r.PesosVenta, Cotizacion = r.CotizacionVenta,
                Obs = string.IsNullOrWhiteSpace(r.Observaciones) ? "Venta (arbitraje)" : r.Observaciones
            };
            var e2 = _db.Registrar(opV, new[]
            {
                new DemoStore.Mov(r.CuentaDebitaVentaId, r.MonedaVenta, r.MontoExtranjeroVenta, 0, "Venta (arbitraje)"),
                new DemoStore.Mov(r.CuentaPesosId, DemoStore.MonedaLocal, 0, r.PesosVenta, "Venta (arbitraje)"),
            }, out var idV);
            if (e2 is not null) { Revertir(); return Ok(ArbitrajeResponse.Error(e2)); }

            return Ok(ArbitrajeResponse.Success(idC, idV));
        }
    }

    private OperacionDto ToDto(DemoStore.OpRow o) => new()
    {
        Id = o.Id, Fecha = o.Fecha, TipoOperacion = o.Tipo, MontoTotalOrigen = o.MontoOrigen, MontoTotalDestino = o.MontoDestino,
        CotizacionAplicada = o.Cotizacion, Observaciones = o.Obs, Anulada = o.Anulada, OperacionOriginalId = o.OriginalId,
        Movimientos = _db.Movs.Where(m => m.OpId == o.Id).Select(m => ToDto(m, o)).ToList()
    };

    private MovimientoDto ToDto(DemoStore.MovRow m, DemoStore.OpRow? o = null)
    {
        o ??= _db.Ops.FirstOrDefault(x => x.Id == m.OpId);
        return new MovimientoDto
        {
            Id = m.Id, OperacionId = m.OpId, CuentaId = m.CuentaId, NombreCuenta = _db.Cuenta(m.CuentaId)?.Nombre ?? "",
            Moneda = m.Moneda, Monto = m.Credito - m.Debito, Fecha = m.Fecha, TipoOperacion = o?.Tipo ?? "",
            Observaciones = m.Detalle, Conciliado = m.Conciliado
        };
    }

    public Task<PaginatedResponse<OperacionDto>> ObtenerOperacionesAsync(DateTime? desde = null, DateTime? hasta = null, string? tipo = null, int page = 1, int pageSize = 50)
    {
        lock (_db.Lock)
        {
            var q = _db.Ops.AsEnumerable();
            if (desde is { } d) q = q.Where(o => o.Fecha.Date >= d.Date);
            if (hasta is { } h) q = q.Where(o => o.Fecha.Date <= h.Date);
            if (!string.IsNullOrWhiteSpace(tipo)) q = q.Where(o => string.Equals(o.Tipo, tipo, StringComparison.OrdinalIgnoreCase));
            var lista = q.OrderByDescending(o => o.Fecha).ThenByDescending(o => o.Id).ToList();
            var items = lista.Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize).Select(ToDto).ToList();
            return Ok(new PaginatedResponse<OperacionDto> { Items = items, TotalCount = lista.Count, Page = page, PageSize = pageSize });
        }
    }

    public Task<OperacionDto?> ObtenerOperacionAsync(int id)
    {
        lock (_db.Lock) return Ok(_db.Ops.FirstOrDefault(o => o.Id == id) is { } o ? ToDto(o) : null);
    }

    public Task<OperacionResponse> AnularOperacionAsync(int id)
    {
        lock (_db.Lock)
        {
            var (ok, msg) = _db.Anular(id);
            return Ok(ok ? OperacionResponse.Success(id) : OperacionResponse.Error(msg));
        }
    }

    // ── Cuentas ────────────────────────────────────────────────
    public Task<List<CuentaDto>> ObtenerCuentasAsync()
    {
        lock (_db.Lock) return Ok(_db.Cuentas.OrderBy(c => c.Id).Select(_db.ToDto).ToList());
    }

    public Task<CuentaDto> CrearCuentaAsync(CrearCuentaRequest r)
    {
        lock (_db.Lock)
        {
            var nom = r.Nombre.Trim();
            if (_db.Cuentas.Any(c => c.Nombre.Equals(nom, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"Ya existe una cuenta llamada \"{nom}\".");
            var c = new DemoStore.CuentaRow { Id = _db.NextCuenta++, Nombre = nom, Tipo = r.Tipo, LimiteDeuda = r.LimiteDeuda };
            foreach (var s in r.Saldos)
            {
                if (s.Saldo != 0) c.Inicial[s.Moneda] = s.Saldo;
                if (s.LimiteDeudaPersonalizado > 0) c.Limites[s.Moneda] = s.LimiteDeudaPersonalizado;
            }
            _db.Cuentas.Add(c);
            return Ok(_db.ToDto(c));
        }
    }

    public Task<CuentaDto> ActualizarCuentaAsync(int cuentaId, CrearCuentaRequest r)
    {
        lock (_db.Lock)
        {
            var c = _db.Cuenta(cuentaId) ?? throw new InvalidOperationException("La cuenta no existe.");
            var nom = r.Nombre.Trim();
            if (_db.Cuentas.Any(x => x.Id != c.Id && x.Nombre.Equals(nom, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"Ya existe una cuenta llamada \"{nom}\".");
            c.Nombre = nom; c.Tipo = r.Tipo; c.LimiteDeuda = r.LimiteDeuda;
            foreach (var s in r.Saldos)
            {
                if (s.LimiteDeudaPersonalizado > 0) c.Limites[s.Moneda] = s.LimiteDeudaPersonalizado;
                else c.Limites.Remove(s.Moneda);
            }
            return Ok(_db.ToDto(c));
        }
    }

    public Task EliminarCuentaAsync(int cuentaId)
    {
        lock (_db.Lock)
        {
            var c = _db.Cuenta(cuentaId) ?? throw new InvalidOperationException("La cuenta no existe.");
            if (_db.Movs.Any(m => m.CuentaId == c.Id))
                throw new InvalidOperationException("No se puede eliminar una cuenta que registra movimientos.");
            if (_db.MonedasDeCuenta(c).Any(m => _db.Saldo(c.Id, m) != 0))
                throw new InvalidOperationException("No se puede eliminar una cuenta con saldo distinto de cero.");
            _db.Cuentas.Remove(c);
            return Task.CompletedTask;
        }
    }

    public Task<PaginatedResponse<MovimientoDto>> ObtenerMovimientosCuentaAsync(int cuentaId, DateTime? desde = null, DateTime? hasta = null, int page = 1, int pageSize = 200)
    {
        lock (_db.Lock)
        {
            var q = _db.Movs.Where(m => m.CuentaId == cuentaId);
            if (desde is { } d) q = q.Where(m => m.Fecha.Date >= d.Date);
            if (hasta is { } h) q = q.Where(m => m.Fecha.Date <= h.Date);
            var lista = q.OrderBy(m => m.Fecha).ThenBy(m => m.Id).ToList();
            var items = lista.Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize).Select(m => ToDto(m)).ToList();
            return Ok(new PaginatedResponse<MovimientoDto> { Items = items, TotalCount = lista.Count, Page = page, PageSize = pageSize });
        }
    }

    public Task<List<SaldoCuentaDto>> ObtenerSaldosCuentaAsync(int cuentaId)
    {
        lock (_db.Lock) return Ok(_db.Cuenta(cuentaId) is { } c ? _db.ToDto(c).Saldos : new List<SaldoCuentaDto>());
    }

    public Task ConciliarMovimientoAsync(int movimientoId, bool conciliado)
    {
        lock (_db.Lock)
        {
            var m = _db.Movs.FirstOrDefault(x => x.Id == movimientoId);
            if (m is not null) m.Conciliado = conciliado;
            return Task.CompletedTask;
        }
    }

    public Task<bool> ObtenerEstadoDiaCerradoAsync() { lock (_db.Lock) return Ok(_db.DiaCerrado); }

    // ── Monedas ────────────────────────────────────────────────
    private static MonedaDto ToDto(DemoStore.MonedaRow m) =>
        new() { Id = m.Id, Codigo = m.Codigo, Nombre = m.Nombre, Activa = m.Activa, TipoPase = m.TipoPase };

    public Task<List<MonedaDto>> ObtenerMonedasAsync()
    {
        lock (_db.Lock) return Ok(_db.Monedas.OrderBy(m => m.Codigo, StringComparer.Ordinal).Select(ToDto).ToList());
    }
    public Task<MonedaLocalDto> ObtenerMonedaLocalAsync() => Ok(new MonedaLocalDto { Codigo = DemoStore.MonedaLocal });

    public Task<MonedaDto> CrearMonedaAsync(CrearMonedaRequest r)
    {
        lock (_db.Lock)
        {
            var cod = r.Codigo.Trim().ToUpperInvariant();
            if (_db.Monedas.Any(m => m.Codigo == cod)) throw new InvalidOperationException($"La moneda {cod} ya existe.");
            var m = new DemoStore.MonedaRow { Id = _db.NextMoneda++, Codigo = cod, Nombre = r.Nombre.Trim(), TipoPase = r.TipoPase };
            _db.Monedas.Add(m);
            return Ok(ToDto(m));
        }
    }

    public Task<MonedaDto> ActualizarMonedaAsync(int id, ActualizarMonedaRequest r)
    {
        lock (_db.Lock)
        {
            var m = _db.Monedas.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("La moneda no existe.");
            m.Nombre = r.Nombre; m.Activa = r.Activa; m.TipoPase = r.TipoPase;
            return Ok(ToDto(m));
        }
    }

    public Task EliminarMonedaAsync(int id)
    {
        lock (_db.Lock)
        {
            var m = _db.Monedas.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("La moneda no existe.");
            if (m.Codigo == DemoStore.MonedaLocal) throw new InvalidOperationException("La moneda local no se puede eliminar.");
            if (_db.Movs.Any(x => x.Moneda == m.Codigo)) throw new InvalidOperationException($"{m.Codigo} tiene movimientos: desactívela en lugar de eliminarla.");
            _db.Monedas.Remove(m);
            return Task.CompletedTask;
        }
    }

    // ── Cotizaciones ───────────────────────────────────────────
    public Task<List<CotizacionDto>> ObtenerCotizacionesHoyAsync()
    {
        lock (_db.Lock)
        {
            var lista = _db.Monedas.Where(m => m.Codigo != DemoStore.MonedaLocal)
                .Select(m => _db.CotizacionHoy(m.Codigo)).Where(c => c is not null)
                .Select(c => new CotizacionDto { Id = 0, CodigoMoneda = c!.Moneda, Fecha = c.Dia, CotizacionCompra = c.Compra, CotizacionVenta = c.Venta })
                .ToList();
            return Ok(lista);
        }
    }

    public Task GuardarCotizacionAsync(CrearCotizacionRequest r)
    {
        lock (_db.Lock)
        {
            var hoy = DateTime.Today;
            var c = _db.Cotizaciones.FirstOrDefault(x => x.Dia.Date == hoy && x.Moneda == r.CodigoMoneda);
            if (c is null) _db.Cotizaciones.Add(new DemoStore.CotRow { Dia = hoy, Moneda = r.CodigoMoneda, Compra = r.CotizacionCompra, Venta = r.CotizacionVenta });
            else { c.Compra = r.CotizacionCompra; c.Venta = r.CotizacionVenta; }
            return Task.CompletedTask;
        }
    }

    // ── Arqueo ─────────────────────────────────────────────────
    public Task<List<ArqueoDto>> RealizarArqueoMultipleAsync(List<CrearArqueoRequest> requests)
    {
        lock (_db.Lock)
        {
            if (_db.DiaCerrado) throw new InvalidOperationException("El día está cerrado: el arqueo no se puede confirmar.");
            var res = new List<ArqueoDto>();
            foreach (var r in requests)
            {
                var sistema = _db.Saldo(r.CuentaId, r.Moneda);
                var dif = DemoStore.R2(r.SaldoArqueo - sistema);
                if (dif != 0)
                {
                    var cot = r.Moneda == DemoStore.MonedaLocal ? 1m : _db.CotizacionHoy(r.Moneda)?.Venta ?? 0m;
                    var obs = dif > 0 ? "Sobrante de caja" : "Faltante de caja";
                    var op = new DemoStore.OpRow
                    {
                        Fecha = DateTime.Now, Tipo = "Arqueo", MonedaOrigen = r.Moneda, MonedaDestino = r.Moneda,
                        MontoOrigen = Math.Abs(dif), MontoDestino = Math.Abs(dif), Cotizacion = cot, Obs = obs,
                        DifArs = DemoStore.R2(dif * cot)
                    };
                    _db.Registrar(op, new[] { new DemoStore.Mov(r.CuentaId, r.Moneda, dif < 0 ? -dif : 0, dif > 0 ? dif : 0, obs) },
                        out _, validarSaldos: false);
                }
                res.Add(new ArqueoDto
                {
                    Id = res.Count + 1, Fecha = DateTime.Now, CuentaId = r.CuentaId, NombreCuenta = _db.Cuenta(r.CuentaId)?.Nombre ?? "",
                    SaldoSistema = sistema, SaldoArqueo = r.SaldoArqueo, Diferencia = dif, Observaciones = r.Observaciones
                });
            }
            return Ok(res);
        }
    }

    // ── Cierre de caja ─────────────────────────────────────────
    private CierreCajaDto ArmarCierre(DemoStore.CierreRow c)
    {
        var ops = _db.Ops.Where(o => o.Fecha.Date == c.Dia.Date && !o.Anulada && o.OriginalId is null).ToList();
        var compras = ops.Where(o => o.Tipo == "Compra").ToList();
        var ventas = ops.Where(o => o.Tipo == "Venta").ToList();
        var monedas = new Dictionary<string, CierreCajaMonedaDto>();
        CierreCajaMonedaDto M(string cod) =>
            monedas.TryGetValue(cod, out var x) ? x : monedas[cod] = new CierreCajaMonedaDto { Moneda = cod };
        foreach (var o in compras) M(o.MonedaDestino).TotalCompras += o.MontoDestino;
        foreach (var o in ventas) M(o.MonedaOrigen).TotalVentas += o.MontoOrigen;
        foreach (var cuenta in _db.Cuentas.Where(x => x.Tipo == "Efectivo"))
            foreach (var mon in _db.MonedasDeCuenta(cuenta)) M(mon).SaldoCaja += _db.Saldo(cuenta.Id, mon);

        return new CierreCajaDto
        {
            Id = c.Id, Fecha = c.Dia, FechaCierre = DateTime.Now, Usuario = "demo",
            CantidadCompras = compras.Count, TotalComprasARS = compras.Sum(o => o.MontoOrigen),
            CantidadVentas = ventas.Count, TotalVentasARS = ventas.Sum(o => o.MontoDestino),
            SaldoCajaARS = _db.Cuentas.Where(x => x.Tipo == "Efectivo").Sum(x => _db.Saldo(x.Id, DemoStore.MonedaLocal)),
            TotalDiferencias = ops.Where(o => o.Tipo == "Arqueo").Sum(o => o.DifArs),
            Observaciones = c.Obs, Cerrado = c.Cerrado, Monedas = monedas.Values.OrderBy(m => m.Moneda, StringComparer.Ordinal).ToList()
        };
    }

    public Task<CierreCajaDto?> ObtenerCierreHoyAsync()
    {
        lock (_db.Lock) return Ok(_db.CierreHoy is { } c ? ArmarCierre(c) : null);
    }

    public Task<CierreCajaDto> GenerarCierreAsync(string observaciones = "")
    {
        lock (_db.Lock)
        {
            var c = _db.CierreHoy;
            if (c is null) { c = new DemoStore.CierreRow { Id = _db.NextCierre++, Dia = DateTime.Today }; _db.Cierres.Add(c); }
            if (c.Cerrado) throw new InvalidOperationException("El cierre de hoy ya fue cerrado definitivamente.");
            c.Obs = observaciones;
            return Ok(ArmarCierre(c));
        }
    }

    public Task<CierreCajaDto> CerrarDefinitivoAsync(int id)
    {
        lock (_db.Lock)
        {
            var c = _db.Cierres.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("El cierre no existe.");
            c.Cerrado = true;
            return Ok(ArmarCierre(c));
        }
    }

    // ── Configuración / PPP / posición ─────────────────────────
    public Task<string?> ObtenerConfiguracionAsync(string clave)
    {
        lock (_db.Lock) return Ok(_db.Config.TryGetValue(clave, out var v) ? v : null);
    }

    public Task<bool> ActualizarConfiguracionAsync(string clave, string valor)
    {
        lock (_db.Lock) { _db.Config[clave] = valor; return Ok(true); }
    }

    public Task<decimal> ObtenerPPPAsync(string moneda) { lock (_db.Lock) return Ok(DemoStore.R5(_db.Ppp(moneda))); }

    public Task<PPPValidacionDto> ValidarVentaPPPAsync(string moneda, decimal cotizacion)
    {
        lock (_db.Lock)
        {
            var ppp = DemoStore.R5(_db.Ppp(moneda));
            return Ok(new PPPValidacionDto
            {
                Moneda = moneda, PPP = ppp, CotizacionVenta = cotizacion,
                Ganancia = ppp > 0 ? DemoStore.R5(cotizacion - ppp) : 0, EsRentable = ppp <= 0 || cotizacion >= ppp
            });
        }
    }

    public Task<List<PosicionDiariaDto>> ObtenerPosicionDiariaAsync(DateTime desde, DateTime hasta)
    {
        lock (_db.Lock)
        {
            var cajas = _db.Cuentas.Where(c => c.Tipo == "Efectivo").ToList();
            var antes = desde.Date.AddTicks(-1);
            var fin = hasta.Date.AddDays(1).AddTicks(-1);
            var lista = _db.Monedas.Where(m => m.Activa).OrderBy(m => m.Codigo, StringComparer.Ordinal).Select(m => new PosicionDiariaDto
            {
                Codigo = m.Codigo, Nombre = m.Nombre, TipoPase = m.TipoPase,
                CapInicial = cajas.Sum(c => _db.Saldo(c.Id, m.Codigo, antes)),
                CapFinal = cajas.Sum(c => _db.Saldo(c.Id, m.Codigo, fin))
            }).ToList();
            return Ok(lista);
        }
    }

    // ── Sync (sin efecto en la demo) ───────────────────────────
    public Task<SyncPushResponse> SyncPushAsync(SyncPushRequest request) => Ok(new SyncPushResponse());
    public Task<SyncPullResponse> SyncPullAsync() => Ok(new SyncPullResponse());
}
