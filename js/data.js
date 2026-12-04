// ═══════════════════════════════════════════════════════════
// Capa de datos de la DEMO — todo vive en memoria del navegador.
// No hay servidor, base de datos ni credenciales: los datos son ficticios
// y se regeneran cada vez que se recarga la página.
// Reglas contables: partida doble por operación, PPP (precio promedio
// ponderado), límites de deuda por divisa y cierre de caja diario.
// ═══════════════════════════════════════════════════════════

export const MONEDA_LOCAL = "ARS";
export const MONTO_ALTO_ARS = 5_000_000;
export const COTIZ_DIFF_PCT = 5;

const round = (n, d = 2) => {
  const f = 10 ** d;
  return Math.sign(n) * Math.round(Math.abs(n) * f + 1e-9) / f;
};
export const r2 = (n) => round(n, 2);
export const r5 = (n) => round(n, 5);

export const dayKey = (d) => {
  const x = new Date(d);
  return `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, "0")}-${String(x.getDate()).padStart(2, "0")}`;
};
export const startOfDay = (d) => { const x = new Date(d); x.setHours(0, 0, 0, 0); return x; };
export const endOfDay = (d) => { const x = new Date(d); x.setHours(23, 59, 59, 999); return x; };
export const addDays = (d, n) => { const x = new Date(d); x.setDate(x.getDate() + n); return x; };

// PRNG determinístico para que la demo siempre arranque con el mismo aspecto
function rng(seed) {
  let s = seed >>> 0;
  return () => { s = (s * 1664525 + 1013904223) >>> 0; return s / 4294967296; };
}

const listeners = new Set();
let S; // estado

export const store = {
  on(fn) { listeners.add(fn); return () => listeners.delete(fn); },
  emit() { listeners.forEach((f) => f()); },
  get s() { return S; },

  // ── Catálogo ───────────────────────────────────────────────
  monedas(soloActivas = true) {
    return S.monedas.filter((m) => !soloActivas || m.activa).sort((a, b) => a.codigo.localeCompare(b.codigo));
  },
  monedasExtranjeras() { return this.monedas().filter((m) => m.codigo !== MONEDA_LOCAL); },
  moneda(codigo) { return S.monedas.find((m) => m.codigo === codigo); },

  cuentas() { return [...S.cuentas].sort((a, b) => a.id - b.id); },
  cuenta(id) { return S.cuentas.find((c) => c.id === Number(id)); },

  saldo(cuentaId, moneda, hasta = null) {
    const c = this.cuenta(cuentaId);
    if (!c) return 0;
    let t = c.inicial[moneda] || 0;
    for (const m of S.movs) {
      if (m.cuentaId === c.id && m.moneda === moneda && (!hasta || m.fecha <= hasta)) t += m.credito - m.debito;
    }
    return r2(t);
  },
  // Monedas en las que una cuenta tiene (o tuvo) saldo
  monedasDeCuenta(c) {
    const set = new Set(Object.keys(c.inicial));
    S.movs.forEach((m) => { if (m.cuentaId === c.id) set.add(m.moneda); });
    return [...set].sort();
  },
  saldosDe(c) {
    return this.monedasDeCuenta(c).map((mon) => ({ moneda: mon, saldo: this.saldo(c.id, mon) }));
  },

  // ── Cotizaciones ───────────────────────────────────────────
  cotizacion(fecha, codigo) {
    return S.cotizaciones.find((c) => c.dia === dayKey(fecha) && c.moneda === codigo) || null;
  },
  cotizacionHoy(codigo) {
    // Si no se cargó hoy, se usa la más reciente anterior (como un precio "arrastrado")
    const hoy = dayKey(new Date());
    const cand = S.cotizaciones.filter((c) => c.moneda === codigo && c.dia <= hoy).sort((a, b) => (a.dia < b.dia ? 1 : -1));
    return cand[0] || null;
  },
  setCotizacion(fecha, moneda, compra, venta) {
    const dia = dayKey(fecha);
    let c = S.cotizaciones.find((x) => x.dia === dia && x.moneda === moneda);
    if (c) { c.compra = compra; c.venta = venta; } else S.cotizaciones.push({ dia, moneda, compra, venta });
    this.emit();
  },
  cotizacionesDelDia(fecha) {
    return S.cotizaciones.filter((c) => c.dia === dayKey(fecha)).sort((a, b) => a.moneda.localeCompare(b.moneda));
  },

  // ── PPP (costo promedio ponderado de la divisa en cartera) ──
  ppp(moneda) {
    let qty = 0, cost = 0;
    const ops = S.ops.filter((o) => o.estado === "Activa" && (o.tipo === "Compra" || o.tipo === "Venta"))
      .sort((a, b) => a.fecha - b.fecha);
    for (const o of ops) {
      if (o.tipo === "Compra" && o.monedaDestino === moneda) { qty += o.montoDestino; cost += o.montoOrigen; }
      else if (o.tipo === "Venta" && o.monedaOrigen === moneda && qty > 0) {
        const avg = cost / qty; const sale = Math.min(o.montoOrigen, qty);
        qty -= sale; cost = avg * qty;
      }
    }
    return qty > 0 ? cost / qty : 0;
  },

  // ── Día cerrado ────────────────────────────────────────────
  get diaCerrado() { return S.cierres.some((c) => c.dia === dayKey(new Date()) && c.cerrado); },
  cierreHoy() { return S.cierres.find((c) => c.dia === dayKey(new Date())) || null; },

  // ── Operaciones ────────────────────────────────────────────
  opsDelDia(fecha = new Date()) {
    const k = dayKey(fecha);
    return S.ops.filter((o) => dayKey(o.fecha) === k).sort((a, b) => a.fecha - b.fecha);
  },

  /**
   * Núcleo atómico: aplica los movimientos de una operación o los rechaza todos.
   * movs: [{cuentaId, moneda, debito, credito, detalle}]
   */
  registrar(op, movs, { forzar = false, validarSaldos = true } = {}) {
    if (!forzar && this.diaCerrado) return { ok: false, msg: "El día está cerrado. No se pueden registrar operaciones." };

    // Simulación de saldos resultantes para validar
    if (validarSaldos) {
      const delta = new Map();
      for (const m of movs) {
        const k = `${m.cuentaId}|${m.moneda}`;
        delta.set(k, (delta.get(k) || 0) + (m.credito || 0) - (m.debito || 0));
      }
      for (const [k, d] of delta) {
        if (d >= 0) continue;
        const [cid, mon] = k.split("|");
        const c = this.cuenta(cid);
        const nuevo = r2(this.saldo(c.id, mon) + d);
        if (nuevo >= 0) continue;
        if (c.tipo === "Efectivo") {
          return { ok: false, msg: `Saldo insuficiente en "${c.nombre}" (${mon}).\nDisponible: ${fmtN(this.saldo(c.id, mon))} — requerido: ${fmtN(-d)}.` };
        }
        if (c.tipo === "Cliente" && !S.config.sinLimiteGeneral) {
          const propio = c.limites?.[mon] || 0;
          const general = S.config.limites[mon] || 0;
          const limite = propio > 0 ? propio : general;
          if (limite > 0 && -nuevo > limite) {
            return { ok: false, msg: `Límite de deuda superado para "${c.nombre}" en ${mon}.\nDeuda resultante: ${fmtN(-nuevo)} — límite: ${fmtN(limite)}.` };
          }
        }
      }
    }

    const id = S.nextOp++;
    const full = {
      id, codigo: String(id).padStart(5, "0"), fecha: op.fecha || new Date(), tipo: op.tipo,
      monedaOrigen: op.monedaOrigen || "", monedaDestino: op.monedaDestino || "",
      montoOrigen: op.montoOrigen || 0, montoDestino: op.montoDestino || 0,
      cotizacion: op.cotizacion || 0, obs: op.obs || "", tipoOp: op.tipoOp || "CLIENTE", estado: "Activa",
      difArs: op.difArs || 0,
    };
    S.ops.push(full);
    for (const m of movs) {
      if (!m.debito && !m.credito) continue;
      S.movs.push({
        id: S.nextMov++, opId: id, fecha: full.fecha, cuentaId: m.cuentaId, moneda: m.moneda,
        debito: r2(m.debito || 0), credito: r2(m.credito || 0), detalle: m.detalle || full.obs || full.tipo, conciliado: false,
      });
    }
    this.emit();
    return { ok: true, id, codigo: full.codigo };
  },

  compraVenta({ esCompra, moneda, monto, cotizacion, pesos, cuentaDivisaId, cuentaArsId, obs, tipoOp = "CLIENTE", fecha, forzar }) {
    const cD = this.cuenta(cuentaDivisaId), cA = this.cuenta(cuentaArsId);
    const detalle = `${esCompra ? "Compra" : "Venta"} ${fmtN(monto)} ${moneda} @ ${fmtN(cotizacion, 5)}`;
    const movs = esCompra
      ? [{ cuentaId: cA.id, moneda: MONEDA_LOCAL, debito: pesos, detalle: `${detalle} (debita ${MONEDA_LOCAL})` },
         { cuentaId: cD.id, moneda, credito: monto, detalle: `${detalle} (acredita ${moneda})` }]
      : [{ cuentaId: cD.id, moneda, debito: monto, detalle: `${detalle} (debita ${moneda})` },
         { cuentaId: cA.id, moneda: MONEDA_LOCAL, credito: pesos, detalle: `${detalle} (acredita ${MONEDA_LOCAL})` }];
    return this.registrar({
      fecha, tipo: esCompra ? "Compra" : "Venta",
      monedaOrigen: esCompra ? MONEDA_LOCAL : moneda, monedaDestino: esCompra ? moneda : MONEDA_LOCAL,
      montoOrigen: esCompra ? pesos : monto, montoDestino: esCompra ? monto : pesos,
      cotizacion, obs: obs || (esCompra ? "Compra de divisa" : "Venta de divisa"), tipoOp,
    }, movs, { forzar });
  },

  creditoDebito({ cuentaCreditoId, cuentaDebitoId, monedaCredito, monedaDebito, montoCredito, montoDebito, cotizacion, obs }) {
    const cc = this.cuenta(cuentaCreditoId), cd = this.cuenta(cuentaDebitoId);
    const movs = [
      { cuentaId: cc.id, moneda: monedaCredito, credito: montoCredito, detalle: obs || `Crédito ${fmtN(montoCredito)} ${monedaCredito}` },
      { cuentaId: cd.id, moneda: monedaDebito, debito: montoDebito, detalle: obs || `Débito ${fmtN(montoDebito)} ${monedaDebito}` },
    ];
    return this.registrar({
      tipo: "Crédito/Débito", monedaOrigen: monedaDebito, monedaDestino: monedaCredito,
      montoOrigen: montoDebito, montoDestino: montoCredito, cotizacion, obs,
    }, movs);
  },

  arqueo(ajustes) {
    // ajustes: [{cuentaId, moneda, diferencia}]
    if (this.diaCerrado) return { ok: false, msg: "El día está cerrado: el arqueo no se puede confirmar." };
    for (const a of ajustes) {
      const cot = a.moneda === MONEDA_LOCAL ? 1 : (this.cotizacionHoy(a.moneda)?.venta || 0);
      this.registrar({
        tipo: "Arqueo", monedaOrigen: a.moneda, monedaDestino: a.moneda, montoOrigen: Math.abs(a.diferencia),
        montoDestino: Math.abs(a.diferencia), cotizacion: cot, obs: a.diferencia > 0 ? "Sobrante de caja" : "Faltante de caja",
        difArs: r2(a.diferencia * cot),
      }, [{
        cuentaId: a.cuentaId, moneda: a.moneda, debito: a.diferencia < 0 ? -a.diferencia : 0,
        credito: a.diferencia > 0 ? a.diferencia : 0, detalle: a.diferencia > 0 ? "Sobrante de caja" : "Faltante de caja",
      }], { validarSaldos: false });
    }
    return { ok: true };
  },

  anular(opId) {
    const op = S.ops.find((o) => o.id === opId);
    if (!op || op.estado !== "Activa") return { ok: false, msg: "La operación ya está anulada." };
    if (this.diaCerrado) return { ok: false, msg: "El día está cerrado: no se pueden anular operaciones." };
    op.estado = "Anulada";
    const now = new Date();
    S.movs.filter((m) => m.opId === opId && !m.anulacion).forEach((m) => {
      S.movs.push({
        id: S.nextMov++, opId, fecha: now, cuentaId: m.cuentaId, moneda: m.moneda,
        debito: m.credito, credito: m.debito, detalle: `Anulación op. ${op.codigo}`, conciliado: false, anulacion: true,
      });
    });
    this.emit();
    return { ok: true };
  },

  puedeAnular(op) {
    return op.estado === "Activa" && ["Compra", "Venta", "Crédito/Débito"].includes(op.tipo) && !this.diaCerrado;
  },

  // ── Movimientos ────────────────────────────────────────────
  movimientos({ cuentaId, cuentaExternaId, moneda, desde, hasta } = {}) {
    const out = [];
    for (const m of S.movs) {
      if (cuentaId && m.cuentaId !== cuentaId) continue;
      if (moneda && m.moneda !== moneda) continue;
      if (desde && m.fecha < startOfDay(desde)) continue;
      if (hasta && m.fecha > endOfDay(hasta)) continue;
      if (cuentaExternaId && !S.movs.some((x) => x.opId === m.opId && x.cuentaId === cuentaExternaId && x.id !== m.id)) continue;
      const op = S.ops.find((o) => o.id === m.opId);
      out.push({ ...m, op, cuenta: this.cuenta(m.cuentaId) });
    }
    return out.sort((a, b) => a.fecha - b.fecha || a.id - b.id);
  },

  // ── Cuentas (ABM) ──────────────────────────────────────────
  crearCuenta({ nombre, tipo, saldos, limites }) {
    const nom = nombre.trim();
    if (S.cuentas.some((c) => c.nombre.toLowerCase() === nom.toLowerCase())) return { ok: false, msg: `Ya existe una cuenta llamada "${nom}".` };
    const c = { id: S.nextCuenta++, nombre: nom, tipo, inicial: {}, limites: {} };
    for (const [mon, v] of Object.entries(saldos || {})) if (v) c.inicial[mon] = v;
    for (const [mon, v] of Object.entries(limites || {})) if (v) c.limites[mon] = v;
    S.cuentas.push(c);
    this.emit();
    return { ok: true, cuenta: c };
  },
  editarCuenta(id, { nombre, tipo }) {
    const c = this.cuenta(id);
    const nom = nombre.trim();
    if (S.cuentas.some((x) => x.id !== c.id && x.nombre.toLowerCase() === nom.toLowerCase())) return { ok: false, msg: `Ya existe una cuenta llamada "${nom}".` };
    c.nombre = nom; c.tipo = tipo;
    this.emit();
    return { ok: true };
  },
  eliminarCuenta(id) {
    const c = this.cuenta(id);
    if (S.movs.some((m) => m.cuentaId === c.id)) return { ok: false, msg: "No se puede eliminar una cuenta que registra movimientos." };
    if (this.saldosDe(c).some((s) => s.saldo !== 0)) return { ok: false, msg: "No se puede eliminar una cuenta con saldo distinto de cero." };
    S.cuentas = S.cuentas.filter((x) => x.id !== c.id);
    this.emit();
    return { ok: true };
  },

  // ── Monedas (ABM) ──────────────────────────────────────────
  agregarMoneda(codigo, nombre, tipoPase) {
    const cod = codigo.trim().toUpperCase();
    if (!cod || !nombre.trim()) return { ok: false, msg: "Ingrese código y nombre." };
    if (S.monedas.some((m) => m.codigo === cod)) return { ok: false, msg: `La moneda ${cod} ya existe.` };
    S.monedas.push({ id: S.nextMoneda++, codigo: cod, nombre: nombre.trim(), tipoPase, activa: true });
    this.emit();
    return { ok: true };
  },
  eliminarMoneda(id) {
    const m = S.monedas.find((x) => x.id === id);
    if (!m) return { ok: false, msg: "No existe la moneda." };
    if (m.codigo === MONEDA_LOCAL) return { ok: false, msg: "La moneda local no se puede eliminar." };
    if (S.movs.some((x) => x.moneda === m.codigo)) return { ok: false, msg: `${m.codigo} tiene movimientos: desactívela en lugar de eliminarla.` };
    S.monedas = S.monedas.filter((x) => x.id !== id);
    this.emit();
    return { ok: true };
  },

  // ── Cierre de caja ─────────────────────────────────────────
  resumenCierre() {
    const ops = this.opsDelDia().filter((o) => o.estado === "Activa");
    const agrupar = (tipo) => {
      const sel = ops.filter((o) => o.tipo === tipo);
      const porMon = {};
      let ars = 0;
      sel.forEach((o) => {
        const mon = tipo === "Compra" ? o.monedaDestino : o.monedaOrigen;
        const monto = tipo === "Compra" ? o.montoDestino : o.montoOrigen;
        const pesos = tipo === "Compra" ? o.montoOrigen : o.montoDestino;
        porMon[mon] = (porMon[mon] || 0) + monto;
        ars += pesos;
      });
      return { cantidad: sel.length, porMoneda: porMon, ars };
    };
    const cajas = [];
    this.cuentas().filter((c) => c.tipo === "Efectivo").forEach((c) => {
      this.saldosDe(c).forEach((s) => cajas.push({ nombre: `${c.nombre} · ${s.moneda}`, saldo: s.saldo }));
    });
    const dif = ops.filter((o) => o.tipo === "Arqueo").reduce((a, o) => a + o.difArs, 0);
    return { compras: agrupar("Compra"), ventas: agrupar("Venta"), cajas, dif: r2(dif), ops };
  },
  generarCierre(obs) {
    const dia = dayKey(new Date());
    let c = S.cierres.find((x) => x.dia === dia);
    if (!c) { c = { dia, cerrado: false, obs: "" }; S.cierres.push(c); }
    c.obs = obs; c.generado = true;
    this.emit();
    return c;
  },
  cerrarDefinitivo() {
    const c = this.cierreHoy();
    if (!c) return false;
    c.cerrado = true;
    this.emit();
    return true;
  },

  // Snapshot/restore: permite que una operación de varias patas (arbitraje) sea atómica
  snapshot() { return structuredClone(S); },
  restore(snap) { S = snap; this.emit(); },

  reset() { S = seed(); this.emit(); },
};

// ── Formateo (es-AR) ──────────────────────────────────────────
export function fmtN(n, dec = 2) {
  return Number(n || 0).toLocaleString("es-AR", { minimumFractionDigits: dec, maximumFractionDigits: dec });
}

// Port del parser de montos de la app: acepta 1.234.567,89 y 1,234,567.89
export function parseMonto(texto) {
  if (texto == null) return 0;
  let t = String(texto).trim();
  if (!t) return 0;
  const puntos = (t.match(/\./g) || []).length;
  const comas = (t.match(/,/g) || []).length;
  if (puntos > 1 || (puntos === 1 && comas === 1 && t.indexOf(".") < t.indexOf(","))) t = t.replace(/\./g, "").replace(",", ".");
  else if (comas > 1 || (comas === 1 && puntos === 1 && t.indexOf(",") < t.indexOf("."))) t = t.replace(/,/g, "");
  else if (comas === 1 && puntos === 0) t = t.replace(",", ".");
  else if (puntos === 1 && comas === 0) {
    const dig = t.length - t.indexOf(".") - 1;
    if (dig === 3 && /^-?\d{1,3}\.\d{3}$/.test(t)) t = t.replace(".", "");
  }
  const n = Number(t);
  return Number.isFinite(n) ? n : 0;
}

// ── Datos iniciales ficticios ─────────────────────────────────
function seed() {
  const hoy = new Date();
  const dias = 8;
  const st = {
    monedas: [
      { id: 1, codigo: "ARS", nombre: "Peso Argentino", tipoPase: "D", activa: true },
      { id: 2, codigo: "USD", nombre: "Dólar Estadounidense", tipoPase: "M", activa: true },
      { id: 3, codigo: "EUR", nombre: "Euro", tipoPase: "M", activa: true },
      { id: 4, codigo: "BRL", nombre: "Real Brasileño", tipoPase: "D", activa: true },
      { id: 5, codigo: "UYU", nombre: "Peso Uruguayo", tipoPase: "D", activa: true },
    ],
    cuentas: [
      { id: 1, nombre: "Caja Principal", tipo: "Efectivo", inicial: { ARS: 9_000_000, USD: 26_000, EUR: 5_000, BRL: 18_000 }, limites: {} },
      { id: 2, nombre: "Caja Secundaria", tipo: "Efectivo", inicial: { ARS: 2_500_000, USD: 9_000 }, limites: {} },
      { id: 3, nombre: "Banco Atlántico", tipo: "Banco", inicial: { ARS: 14_000_000, USD: 40_000 }, limites: {} },
      { id: 4, nombre: "Banco del Plata", tipo: "Banco", inicial: { USD: 22_000, EUR: 6_000 }, limites: {} },
      { id: 5, nombre: "Lucía Fernández", tipo: "Cliente", inicial: { ARS: 0, USD: 1_500 }, limites: { USD: 5_000 } },
      { id: 6, nombre: "Estudio Contable Rivas", tipo: "Cliente", inicial: { ARS: 800_000 }, limites: {} },
      { id: 7, nombre: "Turismo Del Sur S.A.", tipo: "Cliente", inicial: { USD: 3_000, EUR: 1_000 }, limites: {} },
      { id: 8, nombre: "Mayorista Cordillera", tipo: "Proveedor", inicial: { USD: 12_000, ARS: 3_000_000 }, limites: {} },
      { id: 9, nombre: "Cambios Rosario (Proveedor)", tipo: "Proveedor", inicial: { USD: 6_000 }, limites: {} },
    ],
    movs: [], ops: [], cierres: [], cotizaciones: [],
    nextOp: 1, nextMov: 1, nextCuenta: 10, nextMoneda: 6,
    config: { sinLimiteGeneral: false, limites: { USD: 20_000, EUR: 15_000, BRL: 0, UYU: 0, ARS: 5_000_000 } },
  };

  // Cotizaciones de los últimos días (a ARS), con una deriva suave
  const R = rng(20260);
  const base = { USD: [1185, 1218], EUR: [1290, 1342], BRL: [206, 226], UYU: [27.4, 31.2] };
  for (let d = dias; d >= 0; d--) {
    const dia = dayKey(addDays(hoy, -d));
    for (const [mon, [c, v]] of Object.entries(base)) {
      const drift = 1 + (R() - 0.5) * 0.012;
      const dec = mon === "UYU" ? 3 : 2;
      st.cotizaciones.push({ dia, moneda: mon, compra: round(c * drift, dec), venta: round(v * drift, dec) });
    }
  }

  S = st; // las funciones del store trabajan sobre S
  const rand = rng(777);
  const pick = (arr) => arr[Math.floor(rand() * arr.length)];
  const divisas = ["USD", "USD", "USD", "EUR", "BRL"];
  const montos = { USD: [300, 500, 800, 1200, 2000, 2500], EUR: [200, 400, 600, 1000], BRL: [1500, 3000, 5000] };

  for (let d = 7; d >= 0; d--) {
    const nOps = d === 0 ? 4 : 3 + Math.floor(rand() * 2);
    for (let k = 0; k < nOps; k++) {
      let fecha = addDays(hoy, -d);
      if (d === 0) fecha = new Date(Math.max(startOfDay(hoy).getTime() + 60_000 * (20 + k), hoy.getTime() - (nOps - k) * 23 * 60_000));
      else fecha.setHours(9 + k * 2 + Math.floor(rand() * 2), Math.floor(rand() * 59), 0, 0);
      const mon = pick(divisas);
      const monto = pick(montos[mon]);
      const cot = st.cotizaciones.find((c) => c.dia === dayKey(fecha) && c.moneda === mon);
      const esCompra = rand() < 0.55;
      const cotizacion = esCompra ? cot.compra : cot.venta;
      const contra = pick([1, 1, 1, 2, 3, 4, 5, 7]);
      st.cuentas.find((c) => c.id === contra); // (referencia explícita; el contra-lado es la cuenta divisa)
      const res = store.compraVenta({
        esCompra, moneda: mon, monto, cotizacion, pesos: r2(monto * cotizacion), cuentaDivisaId: contra, cuentaArsId: 1,
        obs: esCompra ? "Compra de divisa" : "Venta de divisa", fecha, forzar: true,
      });
      if (!res.ok) { /* se omite si dejaría una caja en negativo */ }
    }
  }
  // Algunos créditos/débitos históricos
  [
    [5, 6, "ARS", 120_000, 3], [7, 8, "USD", 800, 2], [3, 4, "USD", 5_000, 1],
  ].forEach(([cc, cd, mon, monto, d]) => {
    const f = addDays(hoy, -d); f.setHours(16, 10, 0, 0);
    const saveNow = S.nextOp;
    const res = store.registrar({
      fecha: f, tipo: "Crédito/Débito", monedaOrigen: mon, monedaDestino: mon, montoOrigen: monto, montoDestino: monto,
      cotizacion: 1, obs: "Transferencia entre cuentas",
    }, [
      { cuentaId: cc, moneda: mon, credito: monto, detalle: "Transferencia entre cuentas" },
      { cuentaId: cd, moneda: mon, debito: monto, detalle: "Transferencia entre cuentas" },
    ], { forzar: true, validarSaldos: false });
    void saveNow; void res;
  });
  // Marcar como conciliados los movimientos de más de 2 días
  const corte = addDays(hoy, -2);
  st.movs.forEach((m) => { if (m.fecha < startOfDay(corte)) m.conciliado = true; });
  return st;
}

S = seed();
