// Sistema: Reportes, Posición Diaria, Configuración y alta/edición de cuentas.
import { store, MONEDA_LOCAL, fmtN, parseMonto, addDays, dayKey, startOfDay, endOfDay } from "../data.js";
import {
  h, icon, openWindow, notif, confirmar, numInput, selectOf, dateInput, checkbox, toggleSwitch, table, clear,
  fmtFecha, descargarCsv,
} from "../ui.js";

const flexFill = { flex: 1, minHeight: 0, display: "flex", flexDirection: "column" };
const lblS = (t) => h("span", { class: "muted", style: { fontSize: "11px", whiteSpace: "nowrap" } }, t);
const pdfNoDisponible = () => notif.info("Exportar PDF", "La exportación a PDF no está disponible en la demo. Probá con CSV.");
const tiposCuenta = ["Efectivo", "Banco", "Cliente", "Proveedor"];

export function setTheme(t) { document.documentElement.dataset.theme = t; }
export const getTheme = () => document.documentElement.dataset.theme || "dark";

function tabs(defs, big = false) {
  const bar = h("div", { class: "tabs" });
  const body = h("div", { style: { ...flexFill, paddingTop: "6px" } });
  const panes = defs.map((d) => d.render());
  const btns = defs.map((d, i) => h("button", { class: "tab" + (big ? " lg" : ""), onclick: () => sel(i) }, d.title));
  const sel = (i) => { btns.forEach((b, j) => b.classList.toggle("active", i === j)); clear(body).append(panes[i]); };
  bar.append(...btns); sel(0);
  return h("div", { style: flexFill }, bar, body);
}
const headerCard = (ic, title, color = "var(--accent)", pad = "6px 10px") =>
  h("div", { class: "hdr-card", style: { padding: pad, marginBottom: "8px" } }, icon(ic, 18, color), h("span", { class: "semibold", style: { fontSize: "13px" } }, title));

// ═══════════ Reportes ═══════════
export function abrirReportes() {
  const hoy = new Date();
  const f1 = { desde: addDays(hoy, -7), hasta: hoy };
  const t1 = () => {
    const box = h("div", { style: flexFill });
    let rows = [];
    const generar = () => {
      rows = store.s.ops.filter((o) => o.fecha >= startOfDay(f1.desde) && o.fecha <= endOfDay(f1.hasta)).sort((a, b) => b.fecha - a.fecha);
      const g = table([
        { h: "CÓDIGO", cell: (o) => o.codigo }, { h: "FECHA", cell: (o) => fmtFecha(o.fecha) }, { h: "TIPO", cell: (o) => o.tipo },
        { h: "MONTO ORIGEN", cls: "num", cell: (o) => fmtN(o.montoOrigen) }, { h: "MONTO DESTINO", cls: "num", cell: (o) => fmtN(o.montoDestino) },
        { h: "OBSERVACIONES", cls: "trim", cell: (o) => o.obs, tip: (o) => o.obs }, { h: "ESTADO", cell: (o) => o.estado },
      ], rows, { cls: "dense lines", empty: "No hay operaciones en el período." });
      g.style.flex = "1"; grid.replaceChildren(g);
    };
    const grid = h("div", { style: flexFill });
    box.append(h("div", { class: "panel", style: { padding: "6px 10px", marginBottom: "8px", display: "flex", gap: "10px", alignItems: "center", flexWrap: "wrap" } },
      lblS("Desde:"), dateInput(f1.desde, (d) => d && (f1.desde = d), "dense"), lblS("Hasta:"), dateInput(f1.hasta, (d) => d && (f1.hasta = d), "dense"),
      h("button", { class: "btn primary dense", onclick: generar }, "Generar"),
      h("button", { class: "btn secondary dense", onclick: () => {
        descargarCsv("operaciones.csv", [["Código", "Fecha", "Tipo", "Monto origen", "Monto destino", "Observaciones", "Estado"],
          ...rows.map((o) => [o.codigo, fmtFecha(o.fecha), o.tipo, o.montoOrigen, o.montoDestino, o.obs, o.estado])]);
        notif.success("Exportación lista", "Se descargó operaciones.csv");
      } }, "Exportar CSV"),
      h("button", { class: "btn secondary dense", onclick: pdfNoDisponible }, "Exportar PDF")), grid);
    generar();
    return box;
  };
  const f2 = { tipo: "Todos" };
  const t2 = () => {
    const box = h("div", { style: flexFill });
    const grid = h("div", { style: flexFill });
    let rows = [];
    const generar = () => {
      rows = [];
      store.cuentas().filter((c) => f2.tipo === "Todos" || c.tipo === f2.tipo).forEach((c) =>
        store.saldosDe(c).forEach((s) => rows.push({ id: c.id, nombre: c.nombre, tipo: c.tipo, moneda: s.moneda, saldo: s.saldo })));
      const g = table([
        { h: "ID", w: "50px", cell: (r) => r.id }, { h: "CUENTA", cell: (r) => r.nombre }, { h: "TIPO", cell: (r) => r.tipo },
        { h: "MONEDA", cell: (r) => r.moneda },
        { h: "SALDO", cls: "num", cell: (r) => h("span", { style: { color: r.saldo < 0 ? "var(--danger)" : "inherit" } }, fmtN(r.saldo)) },
      ], rows, { cls: "dense lines", empty: "Sin saldos para mostrar." });
      g.style.flex = "1"; grid.replaceChildren(g);
    };
    box.append(h("div", { class: "panel", style: { padding: "6px 10px", marginBottom: "8px", display: "flex", gap: "10px", alignItems: "center", flexWrap: "wrap" } },
      lblS("Tipo:"), h("div", { style: { width: "140px" } }, selectOf(["Todos", ...tiposCuenta], "Todos", (v) => (f2.tipo = v), "dense")),
      h("button", { class: "btn primary dense", onclick: generar }, "Generar"),
      h("button", { class: "btn secondary dense", onclick: () => {
        descargarCsv("saldos_por_cuenta.csv", [["ID", "Cuenta", "Tipo", "Moneda", "Saldo"], ...rows.map((r) => [r.id, r.nombre, r.tipo, r.moneda, r.saldo])]);
        notif.success("Exportación lista", "Se descargó saldos_por_cuenta.csv");
      } }, "Exportar CSV"),
      h("button", { class: "btn secondary dense", onclick: pdfNoDisponible }, "Exportar PDF")), grid);
    generar();
    return box;
  };
  openWindow({
    title: "Reportes", width: 1100, height: 680,
    content: (w) => h("div", { class: "win-pad", style: { padding: "12px" } }, headerCard("chart-line", "Reportes"),
      tabs([{ title: "Operaciones por Fecha", render: t1 }, { title: "Saldos por Cuenta", render: t2 }]),
      h("div", { class: "win-footer", style: { marginTop: "8px" } }, h("button", { class: "btn secondary dense", onclick: () => w.close() }, "Cerrar"))),
  });
}

// ═══════════ Posición Diaria ═══════════
export function abrirPosicionDiaria() {
  const hoy = new Date();
  const f = { desde: hoy, hasta: hoy };
  const gridBox = h("div", { style: { ...flexFill, minHeight: "150px" } });
  const totalEl = h("b", { style: { fontSize: "13px" } });
  const footTotal = h("div", { class: "panel", style: { padding: "5px 12px", borderRadius: "0 0 8px 8px", display: "flex", justifyContent: "flex-end", gap: "10px", alignItems: "center", borderTop: 0 } },
    h("b", { class: "muted", style: { fontSize: "11px" } }, "TOTAL GANANCIA:"), totalEl);

  // Cotización de referencia expresada como "unidades por USD" según el tipo de pase (D/M)
  const ars = (fecha, mon) => {
    if (mon === MONEDA_LOCAL) return 1;
    const c = store.cotizacion(fecha, mon) || store.cotizacionHoy(mon);
    return c ? (c.compra + c.venta) / 2 : 0;
  };
  const cotRef = (fecha, m) => {
    const usd = ars(fecha, "USD"), x = ars(fecha, m.codigo);
    if (!usd || !x) return 0;
    const usdPorUnidad = x / usd;
    return m.tipoPase === "M" ? usdPorUnidad : 1 / usdPorUnidad;
  };
  const aUsd = (cap, cot, pase) => (!cot ? 0 : pase === "M" ? cap * cot : cap / cot);
  const sign = (n) => (n > 0 ? "var(--success)" : n < 0 ? "var(--danger)" : "var(--text-2)");

  const buscar = () => {
    if (startOfDay(f.hasta) < startOfDay(f.desde)) return notif.warning("Rango inválido", "La fecha 'Hasta' no puede ser anterior a 'Desde'.");
    const cajas = store.cuentas().filter((c) => c.tipo === "Efectivo");
    const antes = new Date(startOfDay(f.desde).getTime() - 1), fin = endOfDay(f.hasta);
    const items = store.monedas().map((m) => ({
      m, capI: cajas.reduce((a, c) => a + store.saldo(c.id, m.codigo, antes), 0), capF: cajas.reduce((a, c) => a + store.saldo(c.id, m.codigo, fin), 0),
      cotI: cotRef(f.desde, m), cotF: cotRef(f.hasta, m),
    }));
    if (!items.length) { gridBox.replaceChildren(h("div", { class: "empty-note" }, "No hay monedas activas para mostrar.")); footTotal.classList.add("hidden"); return; }
    footTotal.classList.remove("hidden");
    const tbody = h("tbody");
    const refrescarTotal = () => {
      const t = items.reduce((a, i) => a + i.ganancia, 0);
      totalEl.textContent = fmtN(t); totalEl.style.color = sign(t);
    };
    items.forEach((it) => {
      const usdI = h("td", { class: "num" }), usdF = h("td", { class: "num" }), gan = h("td", { class: "num", style: { fontWeight: 700 } });
      const calc = () => {
        const ui = aUsd(it.capI, it.cotI, it.m.tipoPase), uf = aUsd(it.capF, it.cotF, it.m.tipoPase);
        it.ganancia = uf - ui;
        usdI.textContent = fmtN(ui); usdF.textContent = fmtN(uf); gan.textContent = fmtN(it.ganancia); gan.style.color = sign(it.ganancia);
        refrescarTotal();
      };
      const cell = (key) => {
        const i = numInput({ value: it[key], decimals: 5, onInput: (v) => { it[key] = v; calc(); } });
        i.className = "cell"; return h("td", { class: "num", style: { padding: 0 } }, i);
      };
      tbody.append(h("tr", null, h("td", { style: { fontWeight: 600 } }, it.m.codigo), h("td", null, it.m.nombre), h("td", { class: "c" }, it.m.tipoPase),
        h("td", { class: "num" }, fmtN(it.capI)), cell("cotI"), usdI, h("td", { class: "num" }, fmtN(it.capF)), cell("cotF"), usdF, gan));
      calc();
    });
    const th = (t, c = "") => h("th", { class: c }, t);
    gridBox.replaceChildren(h("div", { class: "grid-wrap", style: { flex: 1, borderRadius: "8px 8px 0 0" } }, h("table", { class: "grid dense lines" },
      h("thead", null, h("tr", null, th("CÓDIGO"), th("MONEDA"), th("T.PASE", "c"), th("CAP. INICIAL", "num"), th("COT. INICIAL", "num"), th("USD INICIAL", "num"),
        th("CAP. FINAL", "num"), th("COT. FINAL", "num"), th("USD FINAL", "num"), th("GANANCIA", "num"))), tbody)));
  };

  openWindow({
    title: "Posición Diaria", width: 1260, height: 620,
    content: (w) => h("div", { class: "win-pad", style: { padding: "12px" } },
      h("div", { class: "hdr-card", style: { padding: "6px 10px", marginBottom: "8px", gap: "8px", borderRadius: "8px" } },
        lblS("Desde"), dateInput(f.desde, (d) => d && (f.desde = d), "dense"),
        h("span", { style: { width: "8px" } }), lblS("Hasta"), dateInput(f.hasta, (d) => d && (f.hasta = d), "dense"),
        h("button", { class: "btn primary dense", style: { marginLeft: "8px" }, onclick: buscar }, "Buscar")),
      h("div", { class: "card", style: { ...flexFill, padding: "6px", borderRadius: "8px" } }, gridBox, footTotal),
      h("div", { class: "muted", style: { fontSize: "11px", marginTop: "8px" } }, "Las cotizaciones inicial y final son editables: la ganancia (en USD) se recalcula al instante."),
      h("div", { class: "win-footer", style: { marginTop: "8px" } }, h("button", { class: "btn secondary dense", onclick: () => w.close() }, "Cerrar"))),
  });
  buscar();
}

// ═══════════ Configuración ═══════════
export function abrirConfiguracion() {
  const hoy = new Date();

  // — General —
  const tGeneral = () => {
    const cfg = store.s.config;
    const limites = h("div", { style: { marginTop: "5px" } });
    let sin = cfg.sinLimiteGeneral;
    const draft = {};
    const pintarLimites = () => {
      limites.style.opacity = sin ? ".45" : "1"; limites.style.pointerEvents = sin ? "none" : "auto";
    };
    limites.append(...store.monedas().map((m) => {
      draft[m.codigo] = cfg.limites[m.codigo] || 0;
      const inp = numInput({ value: draft[m.codigo], blankZero: true, placeholder: "0 (sin límite)", onInput: (v) => (draft[m.codigo] = v) });
      return h("div", { style: { display: "grid", gridTemplateColumns: "70px 1fr 180px", margin: "3px 0", alignItems: "center" } },
        h("b", null, m.codigo), h("span", { class: "muted", style: { margin: "0 8px" } }, m.nombre), inp);
    }));
    pintarLimites();
    const dark = getTheme() === "dark";
    const track = h("div", { style: { width: "56px", height: "30px", borderRadius: "15px", background: "var(--accent)", cursor: "pointer", position: "relative", flex: "none" } });
    const knob = h("div", { style: { position: "absolute", top: "3px", width: "24px", height: "24px", borderRadius: "12px", background: "#fff", display: "grid", placeItems: "center", transition: "left .15s" } });
    const ico = h("span", { class: "icon" }); knob.append(ico); track.append(knob);
    const pintarTema = () => {
      const d = getTheme() === "dark";
      knob.style.left = d ? "3px" : "29px";
      clear(ico).append(icon(d ? "weather-night" : "white-balance-sunny", 14, "#1a6fa8"));
    };
    track.addEventListener("click", () => { setTheme(getTheme() === "dark" ? "light" : "dark"); pintarTema(); });
    void dark; pintarTema();

    const card = (...k) => h("div", { class: "panel p20" }, ...k);
    const t14 = (t) => h("div", { class: "semibold", style: { fontSize: "14px" } }, t);
    return h("div", { style: { overflow: "auto", padding: "20px", display: "flex", flexDirection: "column", gap: "20px" } },
      card(h("div", { class: "row" }, h("div", { class: "spacer" }, t14("Tema de la Aplicación"), h("div", { class: "muted", style: { marginTop: "5px" } }, "Alterna entre tema oscuro y claro")),
        h("div", { class: "row", style: { gap: "15px" } }, h("span", { class: "muted" }, "Oscuro"), track, h("span", { class: "muted" }, "Claro")))),
      card(t14("Información del Sistema"), h("div", { style: { display: "grid", gridTemplateColumns: "150px 1fr", gap: "5px 0", marginTop: "10px" } },
        ...[["Versión:", "1.6.4 (demo)"], ["Base de datos:", "Simulada en memoria del navegador"], ["Aplicación:", "Demo web — réplica visual de la app de escritorio"], ["Datos:", "Ficticios · se reinician al recargar"]]
          .flatMap(([a, b]) => [h("span", { class: "muted" }, a), h("span", null, b)]))),
      card(t14("Límites de Deuda Generales por Divisa"),
        h("div", { class: "muted", style: { fontSize: "12px", margin: "10px 0" } }, "Se aplican a cuentas de tipo Cliente sin límite específico para esa divisa. Dejá un campo en 0 para quitar el límite de esa divisa."),
        h("div", { style: { background: "var(--app-bg)", border: "1px solid var(--border)", borderRadius: "6px", padding: "10px 12px", margin: "4px 0 8px", display: "flex", alignItems: "center" } },
          h("div", { style: { flex: 1 } }, h("div", { class: "semibold", style: { fontSize: "13px" } }, "Sin límite general"),
            h("div", { class: "muted", style: { fontSize: "11px" } }, "Los clientes pueden tomar deuda sin restricción en todas las divisas. Los límites individuales son ignorados mientras esta opción esté activa.")),
          h("div", { style: { marginLeft: "16px" } }, toggleSwitch(sin, (v) => { sin = v; pintarLimites(); }))),
        limites,
        h("div", { class: "row", style: { justifyContent: "flex-end", marginTop: "10px" } },
          h("button", { class: "btn primary sm", style: { padding: "8px 14px", fontSize: "14px" }, onclick: () => {
            cfg.sinLimiteGeneral = sin; Object.assign(cfg.limites, draft);
            notif.success("Límites guardados", sin ? "Sin límite general activado." : "Se actualizaron los límites de deuda por divisa.");
          } }, "Guardar Límites"))));
  };

  // — Monedas —
  const tMonedas = () => {
    let draft = structuredClone(store.s.monedas);
    const nuevo = { codigo: "", nombre: "", pase: "D" };
    const gridBox = h("div", { style: flexFill });
    const pintar = () => {
      const tbody = h("tbody");
      draft.forEach((m) => {
        const cell = (k, w) => { const i = h("input", { class: "cell left", value: m[k], disabled: m.codigo === MONEDA_LOCAL && k === "codigo" }); i.addEventListener("input", () => (m[k] = i.value)); return i; };
        tbody.append(h("tr", null, h("td", null, m.id), h("td", null, cell("codigo")), h("td", null, cell("nombre")),
          h("td", null, selectOf(["D", "M"], m.tipoPase, (v) => (m.tipoPase = v))),
          h("td", { class: "c" }, checkbox(m.activa, (v) => (m.activa = v))),
          h("td", { class: "c" }, h("button", { class: "icon-btn", title: "Eliminar moneda", onclick: async () => {
            const ok = await confirmar("Eliminar moneda", `¿Eliminar la moneda ${m.codigo}?`, "Eliminar", { danger: true });
            if (!ok) return;
            const r = store.eliminarMoneda(m.id);
            if (!r.ok) return notif.error("No se pudo eliminar", r.msg);
            draft = draft.filter((x) => x.id !== m.id); pintar(); notif.success("Moneda eliminada", m.codigo);
          } }, icon("delete", 18, "var(--danger)")))));
      });
      gridBox.replaceChildren(h("div", { class: "grid-wrap", style: { flex: 1 } }, h("table", { class: "grid" },
        h("thead", null, h("tr", null, h("th", { style: { width: "60px" } }, "ID"), h("th", { style: { width: "110px" } }, "CÓDIGO"), h("th", null, "NOMBRE"), h("th", { style: { width: "90px" } }, "T.PASE"), h("th", { class: "c", style: { width: "80px" } }, "ACTIVA"), h("th", { style: { width: "60px" } }))), tbody)));
    };
    pintar();
    const cod = h("input", { class: "input", placeholder: "Ej: CLP", maxLength: 10, oninput: (e) => (nuevo.codigo = e.target.value) });
    const nom = h("input", { class: "input", placeholder: "Ej: Peso Chileno", maxLength: 100, oninput: (e) => (nuevo.nombre = e.target.value) });
    return h("div", { style: { ...flexFill, padding: "10px" } },
      h("div", { class: "panel p16", style: { marginBottom: "15px" } }, h("div", { class: "semibold", style: { marginBottom: "10px" } }, "Agregar Nueva Moneda"),
        h("div", { style: { display: "grid", gridTemplateColumns: "auto 100px auto 1fr auto 80px auto", alignItems: "center", gap: "0 10px" } },
          h("span", { class: "muted" }, "Código:"), cod, h("span", { class: "muted", style: { marginLeft: "10px" } }, "Nombre:"), nom,
          h("span", { class: "muted", style: { marginLeft: "10px" } }, "T.Pase:"), selectOf(["D", "M"], "D", (v) => (nuevo.pase = v)),
          h("button", { class: "btn primary sm", style: { marginLeft: "10px", padding: "9px 14px", fontSize: "14px" }, onclick: () => {
            const r = store.agregarMoneda(nuevo.codigo, nuevo.nombre, nuevo.pase);
            if (!r.ok) return notif.warning("No se pudo agregar", r.msg);
            notif.success("Moneda agregada", nuevo.codigo.toUpperCase());
            draft = structuredClone(store.s.monedas); cod.value = nom.value = ""; nuevo.codigo = nuevo.nombre = ""; pintar();
          } }, "Agregar Moneda"))),
      h("div", { class: "row", style: { justifyContent: "flex-end", gap: "10px", marginBottom: "15px" } },
        h("button", { class: "btn secondary sm", style: { padding: "9px 14px", fontSize: "14px" }, onclick: () => { draft = structuredClone(store.s.monedas); pintar(); notif.info("Datos refrescados"); } }, "Refrescar"),
        h("button", { class: "btn primary sm", style: { padding: "9px 14px", fontSize: "14px" }, onclick: () => {
          const cods = new Set();
          for (const m of draft) {
            const c = m.codigo.trim().toUpperCase();
            if (!c || !m.nombre.trim()) return notif.warning("Datos incompletos", "Todas las monedas necesitan código y nombre.");
            if (cods.has(c)) return notif.warning("Código duplicado", `El código ${c} está repetido.`);
            cods.add(c);
          }
          const antes = store.s.monedas;
          draft.forEach((d) => { const o = antes.find((x) => x.id === d.id); if (o) { o.codigo = d.codigo.trim().toUpperCase(); o.nombre = d.nombre.trim(); o.tipoPase = d.tipoPase; o.activa = d.activa; } });
          store.emit(); notif.success("Cambios guardados", "Las monedas fueron actualizadas.");
        } }, "Guardar Editados")), gridBox);
  };

  // — Cotizaciones del día —
  const tCotiz = () => {
    const st = { fecha: hoy, moneda: store.monedasExtranjeras()[0]?.codigo || "", compra: 0, venta: 0 };
    const gridBox = h("div", { style: flexFill });
    const compra = numInput({ decimals: 5, onInput: (v) => (st.compra = v) }), venta = numInput({ decimals: 5, onInput: (v) => (st.venta = v) });
    const precargar = () => { const c = store.cotizacion(st.fecha, st.moneda); st.compra = c?.compra || 0; st.venta = c?.venta || 0; compra.set(st.compra); venta.set(st.venta); };
    const pintar = () => {
      const rows = store.cotizacionesDelDia(st.fecha);
      const tbody = h("tbody");
      if (!rows.length) tbody.append(h("tr", null, h("td", { colSpan: 4, class: "empty-note" }, "No hay cotizaciones cargadas para esta fecha.")));
      rows.forEach((c) => {
        const ed = (k) => { const i = numInput({ value: c[k], decimals: 5 }); i.className = "cell"; i.style.fontSize = "13px"; i.addEventListener("change", () => { c[k] = parseMonto(i.value); store.setCotizacion(c.dia, c.moneda, c.compra, c.venta); }); return h("td", { class: "num" }, i); };
        tbody.append(h("tr", null, h("td", { style: { fontWeight: 600 } }, c.moneda), h("td", null, c.dia.split("-").reverse().join("/")), ed("compra"), ed("venta")));
      });
      gridBox.replaceChildren(h("div", { class: "grid-wrap", style: { flex: 1 } }, h("table", { class: "grid" },
        h("thead", null, h("tr", null, h("th", { style: { width: "100px" } }, "MONEDA"), h("th", { style: { width: "120px" } }, "FECHA"), h("th", { class: "num" }, "COMPRA"), h("th", { class: "num" }, "VENTA"))), tbody)));
    };
    precargar(); pintar();
    return h("div", { style: { ...flexFill, padding: "10px" } },
      h("div", { class: "row", style: { gap: "10px", margin: "10px 0 15px" } }, h("span", { class: "muted" }, "Fecha:"),
        h("div", { style: { width: "170px" } }, dateInput(hoy, (d) => { if (d) { st.fecha = d; precargar(); pintar(); } })),
        h("button", { class: "btn primary sm", style: { padding: "8px 14px", fontSize: "14px" }, onclick: () => { precargar(); pintar(); } }, "Cargar")),
      h("div", { class: "panel p16", style: { marginBottom: "15px", display: "grid", gridTemplateColumns: "70px 150px 70px 150px 60px 150px auto", gap: "0 10px", alignItems: "center" } },
        h("span", { class: "muted" }, "Moneda:"), selectOf(store.monedasExtranjeras().map((m) => m.codigo), st.moneda, (v) => { st.moneda = v; precargar(); }),
        h("span", { class: "muted", style: { marginLeft: "15px" } }, "Compra:"), compra, h("span", { class: "muted", style: { marginLeft: "15px" } }, "Venta:"), venta,
        h("button", { class: "btn success sm", style: { marginLeft: "15px", padding: "9px 14px", fontSize: "14px" }, onclick: () => {
          if (st.compra <= 0 || st.venta <= 0) return notif.warning("Campo requerido", "Ingrese cotizaciones de compra y venta mayores a cero.");
          if (st.venta < st.compra) return notif.warning("Cotización inválida", "La cotización de venta no puede ser menor a la de compra.");
          store.setCotizacion(st.fecha, st.moneda, st.compra, st.venta); pintar();
          notif.success("Cotización guardada", `${st.moneda}: ${fmtN(st.compra, 5)} / ${fmtN(st.venta, 5)}`);
        } }, "Guardar")), gridBox);
  };

  openWindow({
    title: "Configuración", width: 1050, height: 640,
    content: (w) => h("div", { class: "win-pad" }, headerCard("cog", "Configuración del Sistema", "var(--text-2)", "10px 14px"),
      tabs([{ title: "General", render: tGeneral }, { title: "Monedas", render: tMonedas }, { title: "Cotizaciones del Día", render: tCotiz }], true),
      h("div", { class: "win-footer", style: { marginTop: "12px" } }, h("button", { class: "btn secondary w100", style: { height: "36px" }, onclick: () => w.close() }, "Cerrar"))),
  });
}

// ═══════════ Nueva / Editar Cuenta ═══════════
export function abrirCuentaForm(editId = null) {
  const edit = editId ? store.cuenta(editId) : null;
  const st = { nombre: edit?.nombre || "", tipo: edit?.tipo || "", saldos: {}, limites: {} };
  const monedas = store.monedas();
  const saldosBox = h("div", { class: "panel p16", style: { marginBottom: "16px", display: "none", flex: 1, minHeight: 0, overflow: "auto", background: "var(--card-bg)" } });
  const guardar = h("button", { class: "btn primary w110", onclick: () => {
    const r = edit ? store.editarCuenta(edit.id, st) : store.crearCuenta(st);
    if (!r.ok) return notif.error("No se pudo guardar", r.msg);
    notif.success(edit ? "Cuenta actualizada" : "Cuenta creada", `"${st.nombre.trim()}" (${st.tipo})`);
    win.close();
  } }, "Guardar");
  const validar = () => {
    const ok = st.nombre.trim().length > 0 && !!st.tipo;
    guardar.disabled = !ok;
    guardar.title = ok ? "" : "Ingrese un nombre y seleccione un tipo de cuenta";
  };
  const pintarSaldos = () => {
    saldosBox.style.display = st.tipo ? "block" : "none";
    if (!st.tipo) return;
    const esCliente = st.tipo === "Cliente";
    const tbody = h("tbody");
    monedas.forEach((m) => {
      const saldoCell = edit
        ? h("td", { class: "num" }, fmtN(store.saldo(edit.id, m.codigo)))
        : h("td", { style: { padding: 0 } }, (() => { const i = numInput({ value: st.saldos[m.codigo] || 0, onInput: (v) => (st.saldos[m.codigo] = v) }); i.className = "cell"; i.style.fontSize = "13px"; i.style.padding = "3px 5px"; return i; })());
      const limCell = esCliente ? h("td", { style: { padding: 0 } }, (() => {
        const i = numInput({ value: edit?.limites?.[m.codigo] || st.limites[m.codigo] || 0, blankZero: true, placeholder: "0 = Límite general", onInput: (v) => { st.limites[m.codigo] = v; if (edit) edit.limites[m.codigo] = v; } });
        i.className = "cell"; i.style.fontSize = "13px"; i.style.padding = "3px 5px"; i.title = "0 = hereda el límite general configurado para esta divisa"; return i;
      })()) : null;
      tbody.append(h("tr", null, h("td", { style: { fontWeight: 600 } }, m.codigo), h("td", null, m.nombre), saldoCell, limCell));
    });
    clear(saldosBox).append(h("div", { class: "semibold", style: { marginBottom: "10px" } }, edit ? "Saldos Actuales por Divisa" : "Saldos Iniciales por Divisa"),
      h("div", { class: "grid-wrap", style: { border: 0 } }, h("table", { class: "grid" },
        h("thead", null, h("tr", null, h("th", { style: { width: "90px" } }, "MONEDA"), h("th", null, "NOMBRE"), h("th", { class: "num", style: { width: "160px" } }, edit ? "SALDO" : "SALDO INICIAL"), esCliente ? h("th", { class: "num", style: { width: "180px" } }, "LÍMITE ESPECÍFICO") : null)), tbody)));
  };
  const nombre = h("input", { class: "input", placeholder: "Nombre de la cuenta", value: st.nombre, oninput: (e) => { st.nombre = e.target.value; validar(); } });
  const tipo = h("select", { class: "input" }, h("option", { value: "", disabled: true, selected: !st.tipo }, "Seleccione un tipo..."), ...tiposCuenta.map((t) => h("option", { value: t, selected: t === st.tipo }, t)));
  tipo.addEventListener("change", () => { st.tipo = tipo.value; validar(); pintarSaldos(); });

  const win = openWindow({
    title: edit ? "Editar Cuenta" : "Nueva Cuenta", width: 780, height: 600,
    content: (w) => h("div", { class: "win-pad", style: { padding: "20px" } },
      h("div", { class: "hdr-card", style: { padding: "10px 14px", marginBottom: "20px" } }, icon("bank-plus", 22, "var(--accent)"), h("span", { class: "semibold" }, edit ? "Editar Cuenta" : "Crear Nueva Cuenta")),
      h("div", { style: { display: "grid", gridTemplateColumns: "120px 1fr", gap: "10px 0", alignItems: "center", marginBottom: "16px" } },
        h("span", { class: "muted" }, "Nombre"), nombre, h("span", { class: "muted" }, "Tipo"), tipo),
      saldosBox,
      h("div", { class: "win-footer" }, guardar, h("button", { class: "btn secondary w110", onclick: () => w.close() }, "Cancelar"))),
  });
  validar(); pintarSaldos();
}
