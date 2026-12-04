// Auditoría: Arqueo, Movimientos y Operaciones, Cierre de Caja y Detalle de Cuenta.
import { store, MONEDA_LOCAL, fmtN, addDays, dayKey } from "../data.js";
import {
  h, icon, openWindow, notif, confirmar, numInput, selectOf, dateInput, checkbox, table, clear,
  fmtFecha, fmtHora, colorSaldo, descargarCsv,
} from "../ui.js";

const flexFill = { flex: 1, minHeight: 0, display: "flex", flexDirection: "column" };
const lblS = (t) => h("span", { class: "muted", style: { fontSize: "11px", whiteSpace: "nowrap" } }, t);
const pdfNoDisponible = () => notif.info("Exportar PDF", "La exportación a PDF no está disponible en la demo. Probá con Excel (CSV).");

function tabs(defs) {
  const bar = h("div", { class: "tabs" });
  const body = h("div", { style: { ...flexFill, paddingTop: "6px" } });
  const panes = defs.map((d) => d.render());
  const btns = defs.map((d, i) => h("button", { class: "tab", onclick: () => sel(i) }, d.title));
  const sel = (i) => {
    btns.forEach((b, j) => b.classList.toggle("active", i === j));
    clear(body).append(panes[i]);
  };
  bar.append(...btns); sel(0);
  return h("div", { style: flexFill }, bar, body);
}
const headerCard = (ic, title, color = "var(--accent)") =>
  h("div", { class: "hdr-card", style: { padding: "6px 10px", marginBottom: "8px" } }, icon(ic, 18, color), h("span", { class: "semibold", style: { fontSize: "13px" } }, title));

// ═══════════ Arqueo ═══════════
export function abrirArqueo() {
  const cajas = store.cuentas().filter((c) => c.tipo === "Efectivo");
  const items = store.monedas().map((m) => {
    const ent = cajas.map((c) => ({ id: c.id, saldo: store.saldo(c.id, m.codigo), tiene: store.monedasDeCuenta(c).includes(m.codigo) })).filter((x) => x.tiene);
    const sistema = ent.reduce((a, x) => a + x.saldo, 0);
    return { codigo: m.codigo, nombre: m.nombre, sistema, fisico: sistema, cajas: ent };
  });
  const rows = [];
  const tbody = h("tbody");
  items.forEach((it) => {
    const difEl = h("td", { class: "num" }, fmtN(0));
    const refrescar = () => {
      const d = it.fisico - it.sistema;
      difEl.textContent = fmtN(d);
      difEl.style.color = d === 0 ? "" : d > 0 ? "var(--success)" : "var(--danger)";
      difEl.style.fontWeight = d === 0 ? "" : "700";
    };
    const input = numInput({ value: it.fisico, onInput: (v) => { it.fisico = v; refrescar(); } });
    Object.assign(input.style, { height: "28px", minHeight: "28px", width: "130px", marginLeft: "auto", display: "block" });
    rows.push(h("tr", null,
      h("td", { style: { fontWeight: 600 } }, it.codigo), h("td", null, it.nombre),
      h("td", { class: "num" }, fmtN(it.sistema)), h("td", { class: "num" }, input), difEl));
    refrescar();
  });
  tbody.append(...rows);

  const aceptar = () => {
    const conDif = items.filter((i) => i.fisico - i.sistema !== 0);
    const sinCaja = conDif.filter((i) => !i.cajas.length);
    if (sinCaja.length) notif.warning("Sin cuenta de caja", `Hay diferencia contada en ${sinCaja.map((i) => i.codigo).join(", ")} pero ninguna cuenta Efectivo en esa moneda — ese ajuste no se va a guardar.`);
    const aj = conDif.filter((i) => i.cajas.length);
    if (!aj.length) { notif.success("Arqueo completado", "Sin diferencias — caja cuadra perfectamente."); win.close(); return; }
    const r = store.arqueo(aj.map((i) => ({ cuentaId: i.cajas[0].id, moneda: i.codigo, diferencia: i.fisico - i.sistema })));
    if (!r.ok) return notif.error("Error al realizar el arqueo", r.msg);
    const resumen = aj.map((i) => `${i.codigo}: ${i.fisico - i.sistema > 0 ? "+" : ""}${fmtN(i.fisico - i.sistema)}`).join("  ·  ");
    notif.success("Arqueo registrado", `Ajustes generados — ${resumen}`);
    win.close();
  };
  if (store.diaCerrado) setTimeout(() => notif.warning("Día cerrado", "El día ya está cerrado — el arqueo no se va a poder confirmar."), 200);

  const win = openWindow({
    title: "Arqueo - Caja: TODAS", width: 920, height: Math.min(560, 120 + items.length * 38 + 90),
    content: (w) => h("div", { class: "win-pad" },
      h("div", { class: "grid-wrap", style: { flex: 1 } },
        h("table", { class: "grid lines arqueo" },
          h("thead", null, h("tr", null, h("th", null, "Código"), h("th", null, "Moneda"), h("th", { class: "num" }, "Saldo"), h("th", { class: "num" }, "Arqueo"), h("th", { class: "num" }, "Diferencia"))),
          tbody)),
      h("div", { class: "muted", style: { fontSize: "11px", marginTop: "8px" } }, "Ingresá el efectivo contado en cada moneda. Las diferencias generan ajustes automáticos de sobrante/faltante."),
      h("div", { class: "win-footer" },
        h("button", { class: "btn primary w110", onclick: aceptar }, "Aceptar"),
        h("button", { class: "btn secondary w110", onclick: () => w.close() }, "Salir"))),
  });
}

// ═══════════ Movimientos y Operaciones ═══════════
export function abrirMovimientos() {
  const hoy = new Date();
  const cuentasOpts = [["", "Todas"], ...store.cuentas().map((c) => [String(c.id), c.nombre])];
  const monedasOpts = [["", "Todas"], ...store.monedas().map((m) => [m.codigo, m.codigo])];

  // ── Tab 1: Movimientos por cuenta
  const f1 = { cuenta: "", externa: "", moneda: "", desde: addDays(hoy, -7), hasta: hoy };
  const t1 = () => {
    const out = h("div", { style: flexFill });
    const info = h("span", { class: "muted", style: { fontSize: "11px", flex: 1 } });
    let rows = [];
    const buscar = () => {
      rows = store.movimientos({
        cuentaId: f1.cuenta ? Number(f1.cuenta) : null, cuentaExternaId: f1.externa ? Number(f1.externa) : null,
        moneda: f1.moneda || null, desde: f1.desde, hasta: f1.hasta,
      });
      info.textContent = `${rows.length} movimiento${rows.length === 1 ? "" : "s"} encontrado${rows.length === 1 ? "" : "s"}`;
      const grid = table([
        { h: "FECHA", cell: (m) => fmtFecha(m.fecha) }, { h: "CÓDIGO", cell: (m) => m.op?.codigo },
        { h: "OPERACIÓN", cell: (m) => m.anulacion ? "Anulación" : m.op?.tipo }, { h: "CUENTA", cell: (m) => m.cuenta?.nombre },
        { h: "MON.", cell: (m) => m.moneda }, { h: "DÉBITO", cls: "num", cell: (m) => fmtN(m.debito) }, { h: "CRÉDITO", cls: "num", cell: (m) => fmtN(m.credito) },
        { h: "OBSERVACIONES", cls: "trim", cell: (m) => m.detalle, tip: (m) => m.detalle },
      ], rows, { cls: "dense lines", empty: "No hay movimientos para los filtros seleccionados." });
      grid.style.flex = "1";
      gridBox.replaceChildren(grid);
    };
    const gridBox = h("div", { style: flexFill });
    const filtros = h("div", { class: "panel", style: { padding: "6px 10px", marginBottom: "8px", display: "grid", gridTemplateColumns: "auto 1fr 16px auto 1fr 16px auto 140px", gap: "6px 8px", alignItems: "center" } },
      lblS("Cuenta"), selectOf(cuentasOpts, "", (v) => (f1.cuenta = v), "dense"), h("span"),
      lblS("Cuenta Externa"), selectOf(cuentasOpts, "", (v) => (f1.externa = v), "dense"), h("span"),
      lblS("Moneda"), selectOf(monedasOpts, "", (v) => (f1.moneda = v), "dense"),
      lblS("Desde"), dateInput(f1.desde, (d) => d && (f1.desde = d), "dense"), h("span"),
      lblS("Hasta"), dateInput(f1.hasta, (d) => d && (f1.hasta = d), "dense"));
    out.append(filtros, gridBox,
      h("div", { class: "row", style: { gap: "8px", marginTop: "8px" } }, info,
        h("button", { class: "btn secondary dense", onclick: pdfNoDisponible }, "Exportar PDF"),
        h("button", { class: "btn secondary dense", onclick: () => {
          descargarCsv("movimientos.csv", [["Fecha", "Código", "Operación", "Cuenta", "Moneda", "Débito", "Crédito", "Observaciones"],
            ...rows.map((m) => [fmtFecha(m.fecha), m.op?.codigo, m.anulacion ? "Anulación" : m.op?.tipo, m.cuenta?.nombre, m.moneda, m.debito, m.credito, m.detalle])]);
          notif.success("Exportación lista", "Se descargó movimientos.csv");
        } }, "Exportar Excel"),
        h("button", { class: "btn primary dense", onclick: buscar }, icon("magnify", 14), "Buscar")));
    buscar();
    return out;
  };

  // ── Tab 2: Operaciones (con anulación)
  const f2 = { desde: addDays(hoy, -7), hasta: hoy, tipo: "Todos", cuenta: "", estado: "Todos", codigo: "" };
  const t2 = () => {
    const out = h("div", { style: flexFill });
    const gridBox = h("div", { style: flexFill });
    const generar = () => {
      const ini = new Date(f2.desde); ini.setHours(0, 0, 0, 0); const fin = new Date(f2.hasta); fin.setHours(23, 59, 59, 999);
      const rows = store.s.ops.filter((o) =>
        o.fecha >= ini && o.fecha <= fin && (f2.tipo === "Todos" || o.tipo === f2.tipo) && (f2.estado === "Todos" || o.estado === f2.estado) &&
        (!f2.codigo || o.codigo.includes(f2.codigo.trim())) &&
        (!f2.cuenta || store.s.movs.some((m) => m.opId === o.id && m.cuentaId === Number(f2.cuenta)))).sort((a, b) => b.fecha - a.fecha);
      const grid = table([
        { h: "CÓDIGO", cell: (o) => o.codigo }, { h: "FECHA", cell: (o) => fmtFecha(o.fecha) }, { h: "TIPO", cell: (o) => o.tipo },
        { h: "MONTO ORIGEN", cls: "num", cell: (o) => fmtN(o.montoOrigen) }, { h: "MONTO DESTINO", cls: "num", cell: (o) => fmtN(o.montoDestino) },
        { h: "OBSERVACIONES", cls: "trim", cell: (o) => o.obs, tip: (o) => o.obs },
        { h: "ESTADO", cell: (o) => h("span", { style: { color: o.estado === "Anulada" ? "var(--danger)" : "inherit" } }, o.estado) },
        { h: "", w: "75px", cell: (o) => store.puedeAnular(o) ? h("button", {
          class: "btn danger", style: { fontSize: "10px", padding: "1px 6px", height: "20px", borderRadius: "4px" },
          onclick: async () => {
            const ok = await confirmar("Anular operación", `¿Anular la operación ${o.codigo} (${o.tipo})?\nSe generarán los movimientos inversos.`, "Anular", { danger: true });
            if (!ok) return;
            const r = store.anular(o.id);
            if (!r.ok) return notif.error("No se pudo anular", r.msg);
            notif.success("Operación anulada", `Operación Nº ${o.codigo}`);
            generar();
          },
        }, "Anular") : null },
      ], rows, { cls: "dense lines", empty: "No hay operaciones para los filtros seleccionados." });
      grid.style.flex = "1";
      gridBox.replaceChildren(grid);
    };
    const filtros = h("div", { class: "panel", style: { padding: "6px 10px", marginBottom: "8px", display: "flex", flexDirection: "column", gap: "6px" } },
      h("div", { class: "row", style: { gap: "10px" } }, lblS("Desde:"), dateInput(f2.desde, (d) => d && (f2.desde = d), "dense"),
        lblS("Hasta:"), dateInput(f2.hasta, (d) => d && (f2.hasta = d), "dense"),
        h("button", { class: "btn primary dense", onclick: generar }, "Generar")),
      h("div", { class: "row wrap", style: { gap: "10px" } },
        lblS("Tipo:"), h("div", { style: { width: "140px" } }, selectOf(["Todos", "Compra", "Venta", "Crédito/Débito", "Arqueo"], "Todos", (v) => (f2.tipo = v), "dense")),
        lblS("Cuenta:"), h("div", { style: { width: "160px" } }, selectOf(cuentasOpts, "", (v) => (f2.cuenta = v), "dense")),
        lblS("Estado:"), h("div", { style: { width: "120px" } }, selectOf(["Todos", "Activa", "Anulada"], "Todos", (v) => (f2.estado = v), "dense")),
        lblS("Código:"), h("input", { class: "input dense", style: { width: "110px" }, placeholder: "ej. 00023", oninput: (e) => (f2.codigo = e.target.value) })));
    out.append(filtros, gridBox);
    generar();
    return out;
  };

  openWindow({
    title: "Movimientos y Operaciones", width: 1260, height: 720,
    content: (w) => h("div", { class: "win-pad", style: { padding: "12px" } },
      headerCard("history", "Movimientos y Operaciones"),
      tabs([{ title: "Movimientos por Cuenta", render: t1 }, { title: "Operaciones", render: t2 }]),
      h("div", { class: "win-footer", style: { marginTop: "8px" } }, h("button", { class: "btn secondary dense", onclick: () => w.close() }, "Cerrar"))),
  });
}

// ═══════════ Cierre de Caja ═══════════
export function abrirCierreCaja() {
  const fechaRaw = new Date().toLocaleDateString("es-AR", { weekday: "long", day: "2-digit", month: "long", year: "numeric" });
  const fecha = fechaRaw.charAt(0).toUpperCase() + fechaRaw.slice(1);
  const cierre0 = store.cierreHoy();
  const st = { obs: cierre0?.obs || "", generado: !!cierre0?.generado, cerrado: !!cierre0?.cerrado };
  const content = h("div", { style: { display: "flex", flexDirection: "column", gap: "10px" } });
  const footer = h("div", { class: "row", style: { marginTop: "10px", gap: "8px" } });
  const panel = (...k) => h("div", { class: "panel", style: { padding: "10px 12px", display: "flex", flexDirection: "column", gap: "8px" } }, ...k);
  const T = (t) => h("div", { class: "section-title" }, t);

  const render = () => {
    const r = store.resumenCierre();
    const lado = (titulo, color, d) => h("div", { class: "cierre-card", style: { border: `1px solid ${color}` } },
      h("div", { class: "section-title", style: { color } }, titulo),
      h("div", { class: "row", style: { gap: "8px" } }, lblS("Cantidad:"), h("b", { style: { fontSize: "12px" } }, d.cantidad)),
      ...Object.entries(d.porMoneda).map(([m, v]) => h("div", { style: { fontWeight: 700, fontSize: "11px", color } }, `${m}: ${fmtN(v)}`)),
      h("div", { class: "row", style: { gap: "8px" } }, lblS("Total ARS:"), h("span", { class: "muted", style: { fontSize: "11px" } }, `$${fmtN(d.ars)}`)));
    const sinDif = r.dif === 0;
    const ops = h("div", { style: { maxHeight: "180px", display: "flex", flexDirection: "column" } }, table([
      { h: "HORA", cell: (o) => fmtHora(o.fecha) }, { h: "TIPO", cell: (o) => o.tipo },
      { h: "ORIGEN", cls: "num", cell: (o) => fmtN(o.montoOrigen) }, { h: "DESTINO", cls: "num", cell: (o) => fmtN(o.montoDestino) },
      { h: "COTIZACIÓN", cls: "num", cell: (o) => fmtN(o.cotizacion, 4) }, { h: "OBSERVACIONES", cls: "trim", cell: (o) => o.obs },
    ], r.ops, { cls: "dense lines", empty: "Sin operaciones hoy." }));
    const obs = h("textarea", { class: "input", rows: 2, style: { height: "55px", fontSize: "11px" }, placeholder: "Ingrese observaciones sobre el cierre del día...", value: st.obs, readOnly: st.cerrado });
    obs.addEventListener("input", () => (st.obs = obs.value));
    content.replaceChildren(
      panel(T("RESUMEN DE OPERACIONES DEL DÍA"), h("div", { class: "cierre-grid" }, lado("COMPRAS (Ingreso de divisa)", "var(--success)", r.compras), lado("VENTAS (Salida de divisa)", "var(--danger)", r.ventas))),
      panel(T("SALDOS ACTUALES DE CAJA"), h("div", { class: "row wrap", style: { gap: "10px" } },
        r.cajas.map((c) => h("div", { class: "saldo-card" }, h("div", { class: "muted semibold", style: { fontSize: "11px" } }, c.nombre),
          h("div", { style: { fontSize: "16px", fontWeight: 700, marginTop: "3px" } }, fmtN(c.saldo)))))),
      panel(T("DIFERENCIAS DE ARQUEOS"), h("div", { class: "row", style: { gap: "8px" } }, lblS("Total diferencias del día:"),
        h("b", { style: { fontSize: "15px", color: sinDif ? "var(--success)" : "var(--danger)" } }, `$${fmtN(r.dif)}`))),
      panel(h("div", { class: "row", style: { gap: "10px" } }, T("OPERACIONES DEL DÍA"), lblS(`(${r.ops.length})`)), ops),
      panel(T("OBSERVACIONES"), obs));

    const badge = st.generado || st.cerrado
      ? h("div", { class: "row", style: { gap: "6px", padding: "5px 10px", borderRadius: "6px", fontSize: "11px", fontWeight: 600,
          border: `1px solid ${st.cerrado ? "var(--danger)" : "var(--warning)"}`, background: st.cerrado ? "rgba(220,38,38,.12)" : "rgba(217,119,6,.12)", color: st.cerrado ? "var(--danger)" : "var(--warning)" } },
        icon("information", 14, "var(--warning)"), st.cerrado ? "Cierre cerrado definitivamente" : "Cierre generado - Sin cerrar definitivamente")
      : h("span");
    footer.replaceChildren(badge, h("div", { class: "spacer" }),
      h("button", { class: "btn primary sm", style: { height: "32px", padding: "0 14px" }, disabled: st.cerrado, onclick: () => {
        store.generarCierre(st.obs); st.generado = true; notif.info("Cierre generado", "Revisá el resumen y cerrá el día definitivamente."); render();
      } }, icon("calculator", 14), "Generar Cierre"),
      h("button", { class: "btn success sm", style: { height: "32px", padding: "0 14px" }, disabled: !st.generado || st.cerrado, onclick: async () => {
        const ok = await confirmar("Cerrar el día definitivamente", "¿Cerrar el día definitivamente?\nNo se podrán registrar más operaciones hasta el próximo día.", "Cerrar día", { danger: true });
        if (!ok) return;
        store.generarCierre(st.obs); store.cerrarDefinitivo(); st.cerrado = true;
        notif.success("Día cerrado", "El cierre de caja quedó registrado."); render();
      } }, icon("lock", 14), "Cerrar Definitivo"),
      h("button", { class: "btn secondary sm", style: { width: "90px", height: "32px" }, onclick: () => win.close() }, "Cancelar"));
  };

  const win = openWindow({
    title: "Cierre de Caja Diario", width: 980, height: 700,
    content: () => h("div", { class: "win-pad", style: { padding: "14px" } },
      h("div", { class: "hdr-card", style: { marginBottom: "10px", padding: "8px 12px" } },
        icon("cash-register", 22, "var(--accent)"), h("span", { class: "semibold", style: { fontSize: "15px" } }, "Cierre de Caja Diario"),
        h("div", { class: "spacer" }), h("span", { class: "muted", style: { fontSize: "12px" } }, fecha)),
      h("div", { style: { flex: 1, minHeight: 0, overflow: "auto" } }, content), footer),
  });
  render();
}

// ═══════════ Detalle de Cuenta (con conciliación) ═══════════
export function abrirDetalleCuenta(cuentaId) {
  const cta = store.cuenta(cuentaId);
  if (!cta) return;
  const hoy = new Date();
  const f = { desde: addDays(hoy, -30), hasta: hoy, moneda: "" };
  const saldosEl = h("div", { class: "row", style: { gap: "6px" } });
  const cuerpo = h("div", { style: { display: "flex", flexDirection: "column", gap: "6px" } });
  let monedaSel = null;
  const monOpts = [["", "Todas"], ...store.monedasDeCuenta(cta).map((m) => [m, m])];
  const monSelect = selectOf(monOpts, "", (v) => (f.moneda = v), "dense");

  const renderSaldos = () => {
    saldosEl.replaceChildren(h("span", { class: "muted semibold", style: { fontSize: "11px", marginRight: "4px" } }, "Saldos actuales:"),
      ...store.saldosDe(cta).map((s) => h("button", {
        class: "btn", title: "Filtrar movimientos por esta moneda",
        style: { background: "var(--app-bg)", border: "1px solid var(--border)", borderRadius: "4px", padding: "3px 8px", gap: "6px" },
        onclick: () => { f.moneda = s.moneda; monSelect.value = s.moneda; render(); },
      }, h("b", { class: "muted", style: { fontSize: "11px" } }, s.moneda), h("b", { style: { fontSize: "12px", color: colorSaldo(s.saldo) } }, fmtN(s.saldo)))));
  };
  void monedaSel;

  const seccion = (titulo, ic, color, movs, vacio) => {
    const totales = {};
    movs.forEach((m) => { const t = (totales[m.moneda] ||= { d: 0, c: 0 }); t.d += m.debito; t.c += m.credito; });
    const grid = movs.length ? table([
      { h: "FECHA", w: "130px", cell: (m) => fmtFecha(m.fecha) }, { h: "CÓDIGO OPERACIÓN", w: "120px", cell: (m) => m.op?.codigo },
      { h: "DETALLE", cls: "trim", cell: (m) => m.detalle, tip: (m) => m.detalle }, { h: "MONEDA", w: "70px", cell: (m) => m.moneda },
      { h: "DEBE", w: "110px", cls: "num", cell: (m) => (m.debito ? fmtN(m.debito) : "") }, { h: "HABER", w: "110px", cls: "num", cell: (m) => (m.credito ? fmtN(m.credito) : "") },
      { h: "CONCILIAR", w: "80px", cls: "c", cell: (m) => checkbox(m.conciliado, (v) => { m.conciliado = v; store.s.movs.find((x) => x.id === m.id).conciliado = v; render(); }) },
    ], movs, { cls: "dense lines" }) : h("div", { class: "panel", style: { padding: "4px 8px", textAlign: "center", fontSize: "11px", color: "var(--text-2)", background: "var(--app-bg)" } }, vacio);
    if (movs.length) grid.style.maxHeight = "400px";
    const tot = movs.length ? h("div", { style: { margin: "2px 0 6px" } }, Object.entries(totales).map(([mon, t]) =>
      h("div", { style: { display: "grid", gridTemplateColumns: "1fr 110px 110px 80px", margin: "2px 0", alignItems: "center" } },
        h("div", { class: "right", style: { fontSize: "11px", fontWeight: 700, paddingRight: "8px" } }, "TOTALES", h("span", { class: "muted" }, ` (${mon}):`)),
        h("div", { class: "total-badge" }, fmtN(t.d)), h("div", { class: "total-badge" }, fmtN(t.c)), h("span")))) : null;
    return [h("div", { class: "row", style: { gap: "6px", marginTop: "4px" } }, icon(ic, 15, color), h("b", { style: { fontSize: "11px", color } }, titulo)), grid, tot];
  };

  function render() {
    renderSaldos();
    const movs = store.movimientos({ cuentaId: cta.id, moneda: f.moneda || null, desde: f.desde, hasta: f.hasta });
    cuerpo.replaceChildren(
      ...seccion("Movimientos Conciliados", "check-circle-outline", "var(--success)", movs.filter((m) => m.conciliado), "No hay movimientos conciliados en el período seleccionado."),
      ...seccion("Pendientes de Conciliar", "clock-outline", "var(--warning)", movs.filter((m) => !m.conciliado), "No hay movimientos pendientes de conciliar."));
  }

  const win = openWindow({
    title: "Detalle de Cuenta", width: 1100, height: 720,
    content: (w) => h("div", { class: "win-pad", style: { padding: "10px 14px" } },
      h("div", { class: "hdr-card", style: { padding: "6px 10px", marginBottom: "8px", borderRadius: "6px" } },
        icon("bank", 20, "var(--accent)"), h("b", { style: { fontSize: "15px" } }, cta.nombre), h("span", { class: "chip-tipo" }, cta.tipo),
        h("div", { class: "spacer" }), saldosEl),
      h("div", { class: "card", style: { ...flexFill, padding: "10px 12px", borderRadius: "6px" } },
        h("div", { class: "row wrap", style: { gap: "6px 10px", marginBottom: "8px" } },
          lblS("Desde"), h("div", { style: { width: "140px" } }, dateInput(f.desde, (d) => d && (f.desde = d), "dense")),
          lblS("Hasta"), h("div", { style: { width: "140px" } }, dateInput(f.hasta, (d) => d && (f.hasta = d), "dense")),
          lblS("Moneda"), h("div", { style: { width: "110px" } }, monSelect),
          h("button", { class: "btn primary dense", onclick: render }, "Filtrar"),
          h("button", { class: "btn secondary dense", onclick: () => { f.desde = addDays(hoy, -30); f.hasta = hoy; f.moneda = ""; monSelect.value = ""; w.body.querySelectorAll("input[type=date]").forEach((i, k) => (i.value = dayKey(k ? f.hasta : f.desde))); render(); } }, "Limpiar Filtro")),
        h("div", { style: { flex: 1, minHeight: 0, overflow: "auto" } }, cuerpo)),
      h("div", { class: "row", style: { marginTop: "12px", gap: "10px" } },
        h("button", { class: "btn secondary", style: { height: "40px" }, onclick: pdfNoDisponible }, "Exportar PDF"),
        h("button", { class: "btn secondary", style: { height: "40px" }, onclick: () => {
          const movs = store.movimientos({ cuentaId: cta.id, moneda: f.moneda || null, desde: f.desde, hasta: f.hasta });
          descargarCsv(`detalle_${cta.nombre.replace(/\W+/g, "_")}.csv`, [["Fecha", "Código", "Detalle", "Moneda", "Debe", "Haber", "Conciliado"],
            ...movs.map((m) => [fmtFecha(m.fecha), m.op?.codigo, m.detalle, m.moneda, m.debito, m.credito, m.conciliado ? "Sí" : "No"])]);
          notif.success("Exportación lista", "Se descargó el detalle de la cuenta (CSV).");
        } }, "Exportar Excel"),
        h("div", { class: "spacer" }),
        h("button", { class: "btn secondary w100", style: { height: "40px" }, onclick: () => w.close() }, "Cerrar"))),
  });
  render();
}
