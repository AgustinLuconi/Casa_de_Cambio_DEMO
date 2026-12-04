// Ventanas de operaciones: Compra, Venta, Compra/Venta (arbitraje) y Crédito/Débito.
import { store, MONEDA_LOCAL, MONTO_ALTO_ARS, COTIZ_DIFF_PCT, fmtN, r2, r5 } from "../data.js";
import { h, icon, openWindow, notif, confirmar, numInput, autocomplete, selectOf, tagsDeCuentas } from "../ui.js";

// Todas las cuentas son operables en cualquier moneda; por defecto se propone la primera caja Efectivo.
const todasTags = () => tagsDeCuentas(store.cuentas());
function primeraCaja(moneda) {
  const tags = todasTags();
  const efectivos = tags.filter((t) => t.cuenta.tipo === "Efectivo");
  return efectivos.find((t) => store.saldo(t.id, moneda) !== 0) || efectivos[0] || tags[0] || null;
}
const place = (el, col, row, span = 1) => { el.style.gridColumn = span > 1 ? `${col} / span ${span}` : `${col}`; el.style.gridRow = `${row}`; return el; };
const lab = (t, sec = false) => h("div", { class: "lbl" + (sec ? " sec" : "") }, t);
const errorBox = () => {
  const txt = h("span", { style: { whiteSpace: "pre-line" } });
  const box = h("div", { class: "err-box hidden" }, icon("alert-circle", 16), txt);
  box.show = (m) => { txt.textContent = m; box.classList.remove("hidden"); };
  box.hide = () => box.classList.add("hidden");
  return box;
};

// Advertencias comunes (cotización inusual, PPP, monto alto). Devuelve false si el usuario cancela.
async function advertencias({ esCompra, moneda, cotizacion, cotDia, pesos }) {
  if (cotDia > 0) {
    const diff = (Math.abs(cotizacion - cotDia) / cotDia) * 100;
    if (diff > COTIZ_DIFF_PCT) {
      const ok = await confirmar("Cotización inusual",
        `La cotización ingresada (${fmtN(cotizacion, 5)}) difiere un ${fmtN(diff, 1)}% de la cotización del día (${fmtN(cotDia, 5)}).\n\n¿Desea continuar?`, "Continuar de todas formas");
      if (!ok) return false;
    }
  }
  if (!esCompra) {
    const ppp = store.ppp(moneda);
    if (ppp > 0 && cotizacion < ppp) {
      const ok = await confirmar("Venta por debajo del PPP",
        `Está vendiendo ${moneda} a ${fmtN(cotizacion, 5)} pero su costo promedio (PPP) es ${fmtN(ppp, 5)}.\nPérdida estimada: $${fmtN(ppp - cotizacion)} por unidad.\n\n¿Desea continuar de todas formas?`, "Continuar de todas formas");
      if (!ok) return false;
    }
  }
  if (pesos > MONTO_ALTO_ARS) {
    const ok = await confirmar("Monto elevado", `El monto en ${MONEDA_LOCAL} ($${fmtN(pesos)}) supera los $5.000.000.\n\n¿Desea continuar?`, "Continuar de todas formas");
    if (!ok) return false;
  }
  return true;
}

// ═══════════ Compra / Venta (misma ventana, 5 diferencias) ═══════════
export function abrirCompraVenta(esCompra) {
  const monedas = store.monedasExtranjeras();
  const st = { moneda: monedas[0]?.codigo || "", monto: 0, cot: 0, ingresa: 0, cotDia: 0, obs: "", divisa: null, ars: primeraCaja(MONEDA_LOCAL) };
  const err = errorBox();

  const cmb = selectOf(monedas.map((m) => m.codigo), st.moneda, (v) => { st.moneda = v; cambiarMoneda(); });
  const nombre = h("input", { class: "input", readOnly: true, tabIndex: -1 });
  const pesosEl = numInput({ readOnly: true });
  const vueltoEl = numInput({ readOnly: true });
  const montoEl = numInput({ onInput: (v) => { st.monto = v; recalc(); } });
  const cotEl = numInput({ decimals: 5, onInput: (v) => { st.cot = v; recalc(); } });
  const ingresaEl = numInput({ onInput: (v) => { st.ingresa = v; recalc(); } });
  const obsEl = h("input", { class: "input", oninput: (e) => (st.obs = e.target.value) });

  // Lado divisa = rojo; lado ARS = verde (misma convención visual que la app)
  // En Compra: Acredita (divisa) / Debita (ARS). En Venta: Debita (divisa) / Acredita (ARS).
  const acDivisa = autocomplete({ cls: "cuenta-roja", onSelect: (it) => (st.divisa = it) });
  const acArs = autocomplete({ cls: "cuenta-verde", onSelect: (it) => (st.ars = it) });

  function recalc() {
    const pesos = r2(st.monto * st.cot);
    pesosEl.set(pesos);
    vueltoEl.set(r2(st.ingresa - pesos));
  }
  function cambiarMoneda() {
    nombre.value = store.moneda(st.moneda)?.nombre || "";
    const tags = todasTags();
    acDivisa.setItems(tags, primeraCaja(st.moneda));
    const c = store.cotizacionHoy(st.moneda);
    st.cotDia = c ? (esCompra ? c.compra : c.venta) : 0;
    st.cot = st.cotDia; cotEl.set(st.cot);
    recalc();
  }
  acArs.setItems(todasTags(), st.ars);
  cambiarMoneda();

  async function aceptar() {
    err.hide();
    if (!st.moneda) return notif.warning("Sin moneda", esCompra ? "Seleccione la moneda a comprar." : "Seleccione la moneda a vender.");
    if (st.monto <= 0) return notif.warning("Campo requerido", "Ingrese un monto en moneda extranjera mayor a cero.");
    if (st.cot <= 0) return notif.warning("Campo requerido", "Ingrese una cotización válida.");
    if (!st.divisa) return notif.warning("Selección incompleta", esCompra ? "Seleccione la cuenta donde se acreditará la divisa." : "Seleccione la cuenta de divisa a debitar.");
    if (!st.ars) return notif.warning("Sin cuenta ARS", esCompra ? "Seleccione la cuenta ARS a debitar." : "Seleccione la cuenta ARS a acreditar.");

    const pesos = r2(st.monto * st.cot);
    const ok = await confirmar(esCompra ? "Confirmar Compra" : "Confirmar Venta",
      esCompra
        ? `Comprar ${fmtN(st.monto)} ${st.moneda} a ${fmtN(st.cot, 5)}\nAcredita en: ${st.divisa.label}\nDebita $${fmtN(pesos)} de: ${st.ars.label}\n\n¿Confirmar la operación?`
        : `Vender ${fmtN(st.monto)} ${st.moneda} a ${fmtN(st.cot, 5)}\nDebita de: ${st.divisa.label}\nAcredita $${fmtN(pesos)} en: ${st.ars.label}\n\n¿Confirmar la operación?`,
      "Confirmar");
    if (!ok) return;
    if (!(await advertencias({ esCompra, moneda: st.moneda, cotizacion: st.cot, cotDia: st.cotDia, pesos }))) return;

    const r = store.compraVenta({
      esCompra, moneda: st.moneda, monto: st.monto, cotizacion: r5(st.cot), pesos, cuentaDivisaId: st.divisa.id, cuentaArsId: st.ars.id,
      obs: st.obs.trim() || undefined,
    });
    if (!r.ok) return err.show(r.msg);
    notif.success(esCompra ? "Compra registrada" : "Venta registrada", `Operación Nº ${r.codigo} · ${fmtN(st.monto)} ${st.moneda} a ${fmtN(st.cot, 5)}`);
    win.close();
  }

  const lblDiv = esCompra ? "Acredita en cuenta" : "Debita de cuenta";
  const lblArs = esCompra ? "Debita de cuenta" : "Acredita en cuenta";
  const win = openWindow({
    title: esCompra ? "Compra de Divisa" : "Venta de Divisa", width: 740, height: 580,
    content: (w) => h("div", { class: "win-pad" },
      h("div", { class: "hdr-card", style: { marginBottom: "14px" } },
        icon(esCompra ? "cart-arrow-down" : "cart-arrow-up", 22, esCompra ? "var(--success)" : "var(--danger)"),
        h("span", { class: "semibold" }, esCompra ? "Registrar Compra (Ingreso de Divisa)" : "Registrar Venta (Salida de Divisa)")),
      h("div", { class: "form-grid stack", style: { gridTemplateColumns: "130px 160px 140px 1fr", flex: 1 } },
        place(lab("Moneda"), 1, 1),
        place(h("div", { style: { display: "grid", gridTemplateColumns: "95px 1fr", gap: "8px" } }, cmb, nombre), 2, 1, 3),
        place(lab("Mon. Extranjera"), 1, 2), place(montoEl, 2, 2),
        place(h("div", { class: "lbl", style: { padding: "0 8px 0 10px" } }, lblDiv), 3, 2), place(acDivisa, 4, 2),
        place(lab("Ingresa"), 1, 3), place(ingresaEl, 2, 3),
        place(lab("Vuelto", true), 1, 4), place(vueltoEl, 2, 4),
        place(lab("Cotización"), 1, 5), place(cotEl, 2, 5),
        place(lab("Pesos"), 1, 6), place(pesosEl, 2, 6),
        place(h("div", { class: "lbl", style: { padding: "0 8px 0 10px" } }, lblArs), 3, 6), place(acArs, 4, 6),
        place(lab("Observaciones", true), 1, 7), place(obsEl, 2, 7, 3),
        place(lab("Tipo operación", true), 1, 8), place(selectOf(["Normal"], "Normal"), 2, 8)),
      err,
      h("div", { class: "win-footer" },
        h("button", { class: "btn primary w110", onclick: aceptar }, "Aceptar"),
        h("button", { class: "btn secondary w110", onclick: () => w.close() }, "Cancelar"))),
  });
  return win;
}

// ═══════════ Compra / Venta simultánea (arbitraje) ═══════════
export function abrirArbitraje() {
  const monedas = store.monedasExtranjeras();
  const lado = (esCompra) => {
    const s = { moneda: monedas[0]?.codigo || "", monto: 0, cot: 0, pesos: 0, cotDia: 0, cuenta: null };
    const montoEl = numInput({ cls: "bigger", onInput: (v) => { s.monto = v; s.pesos = r2(s.monto * s.cot); pesosEl.set(s.pesos); } });
    montoEl.style.fontSize = "18px";
    const cotEl = numInput({ decimals: 5, onInput: (v) => { s.cot = v; s.pesos = r2(s.monto * s.cot); pesosEl.set(s.pesos); } });
    const pesosEl = numInput({ onInput: (v) => { s.pesos = v; if (s.monto > 0) { s.cot = r5(v / s.monto); cotEl.set(s.cot); } } });
    const ac = autocomplete({ cls: "", onSelect: (it) => (s.cuenta = it) });
    const cambiar = () => {
      ac.setItems(todasTags(), primeraCaja(s.moneda));
      const c = store.cotizacionHoy(s.moneda);
      s.cotDia = c ? (esCompra ? c.compra : c.venta) : 0;
      s.cot = s.cotDia; cotEl.set(s.cot);
      s.pesos = r2(s.monto * s.cot); pesosEl.set(s.pesos);
    };
    const cmb = selectOf(monedas.map((m) => m.codigo), s.moneda, (v) => { s.moneda = v; cambiar(); });
    cambiar();
    const color = esCompra ? "#1E88E5" : "#E53935";
    const row = (l, el) => [h("div", { class: "lbl sec" }, l), el];
    const card = h("div", { style: { background: "var(--card-bg)", border: `2px solid ${color}`, borderRadius: "8px", padding: "16px", marginBottom: "12px" } },
      h("div", { style: { fontSize: "16px", fontWeight: 700, color, marginBottom: "10px" } }, esCompra ? "Compra" : "Venta"),
      h("div", { style: { display: "grid", gridTemplateColumns: "110px 1fr", gap: "10px 0", alignItems: "center" } },
        row("Moneda", cmb), row("Mon. Extranjera", montoEl),
        h("div", { class: "lbl sec" }, "Cotización"),
        h("div", { style: { display: "grid", gridTemplateColumns: "1fr 1fr", gap: "8px" } }, cotEl,
          h("div", null, h("div", { class: "muted", style: { fontSize: "11px", marginBottom: "2px" } }, "Pesos"), pesosEl)),
        row(esCompra ? "Acredita en" : "Debita de", ac)));
    return { s, card };
  };
  const compra = lado(true), venta = lado(false);
  const st = { obs: "", tipo: "CLIENTE" };
  const err = errorBox();

  async function aceptar() {
    err.hide();
    const c = compra.s, v = venta.s;
    if (c.monto <= 0 && v.monto <= 0) return notif.warning("Campo requerido", "Ingrese al menos un monto en Compra o Venta.");
    const lados = [];
    if (c.monto > 0) {
      if (c.cot <= 0) return notif.warning("Campo requerido", "Ingrese una cotización válida para la compra.");
      if (!c.cuenta) return notif.warning("Selección incompleta", "Seleccione la cuenta donde se acreditará la compra.");
      lados.push({ esCompra: true, s: c });
    }
    if (v.monto > 0) {
      if (v.cot <= 0) return notif.warning("Campo requerido", "Ingrese una cotización válida para la venta.");
      if (!v.cuenta) return notif.warning("Selección incompleta", "Seleccione la cuenta de la que se debitará la venta.");
      lados.push({ esCompra: false, s: v });
    }
    const resumen = lados.map((l) => `${l.esCompra ? "Comprar" : "Vender"} ${fmtN(l.s.monto)} ${l.s.moneda} a ${fmtN(l.s.cot, 5)} ($${fmtN(l.s.pesos)})`).join("\n");
    if (!(await confirmar("Confirmar Compra / Venta", `${resumen}\n\n¿Confirmar la operación?`, "Confirmar"))) return;
    for (const l of lados) if (!(await advertencias({ esCompra: l.esCompra, moneda: l.s.moneda, cotizacion: l.s.cot, cotDia: l.s.cotDia, pesos: l.s.pesos }))) return;

    const snap = store.snapshot(); // atomicidad: o se guardan las dos patas o ninguna
    const codigos = [];
    for (const l of lados) {
      const caja = primeraCaja(MONEDA_LOCAL);
      const r = store.compraVenta({
        esCompra: l.esCompra, moneda: l.s.moneda, monto: l.s.monto, cotizacion: l.s.cot, pesos: l.s.pesos,
        cuentaDivisaId: l.s.cuenta.id, cuentaArsId: caja.id, obs: st.obs.trim() || undefined, tipoOp: st.tipo,
      });
      if (!r.ok) { store.restore(snap); return err.show(r.msg); }
      codigos.push(r.codigo);
    }
    notif.success("Operaciones registradas", `Operaciones Nº ${codigos.join(" y ")}`);
    win.close();
  }

  const win = openWindow({
    title: "Compra / Venta", width: 620, height: 780,
    content: (w) => h("div", { class: "win-pad", style: { overflow: "auto" } },
      compra.card, venta.card, err,
      h("div", { style: { display: "grid", gridTemplateColumns: "110px 1fr", gap: "10px 0", alignItems: "center", marginTop: "12px" } },
        h("div", { class: "lbl sec" }, "Tipo operación"),
        h("div", { style: { width: "160px" } }, selectOf(["CLIENTE", "CASA"], "CLIENTE", (v) => (st.tipo = v))),
        h("div", { class: "lbl sec" }, "Observaciones"),
        h("input", { class: "input", oninput: (e) => (st.obs = e.target.value) })),
      h("div", { class: "win-footer" },
        h("button", { class: "btn primary w110", onclick: aceptar }, "Aceptar"),
        h("button", { class: "btn secondary w110", onclick: () => w.close() }, "Cancelar"))),
  });
}

// ═══════════ Crédito / Débito ═══════════
export function abrirCreditoDebito() {
  const monedas = store.monedas();
  const st = { moneda: monedas[0]?.codigo || "", cred: 0, deb: 0, cotC: 0, cotD: 0, obs: "", cuentaC: null, cuentaD: null };
  const err = errorBox();
  let espejando = false, manualC = false, manualD = false;

  const nombre = h("input", { class: "input", readOnly: true, tabIndex: -1 });
  const pesosC = numInput({ readOnly: true, cls: "" }), pesosD = numInput({ readOnly: true });
  const recalc = () => { pesosC.set(r2(st.cred * st.cotC)); pesosD.set(r2(st.deb * st.cotD)); };
  const impC = numInput({ cls: "bigger", onInput: (v) => {
    st.cred = v; recalc(); if (espejando) return;
    manualC = v > 0;
    if (v > 0 && !manualD) { espejando = true; st.deb = v; impD.set(v); recalc(); espejando = false; }
  } });
  const impD = numInput({ cls: "bigger", onInput: (v) => {
    st.deb = v; recalc(); if (espejando) return;
    manualD = v > 0;
    if (v > 0 && !manualC) { espejando = true; st.cred = v; impC.set(v); recalc(); espejando = false; }
  } });
  const cotCEl = numInput({ decimals: 5, onInput: (v) => { st.cotC = v; recalc(); } });
  const cotDEl = numInput({ decimals: 5, onInput: (v) => { st.cotD = v; recalc(); } });
  [cotCEl, cotDEl, pesosC, pesosD].forEach((e) => { e.style.background = "var(--sidebar-bg)"; e.style.color = "var(--text-2)"; });
  const acC = autocomplete({ cls: "cuenta-roja", onSelect: (it) => (st.cuentaC = it) });
  const acD = autocomplete({ cls: "cuenta-verde", onSelect: (it) => (st.cuentaD = it) });

  const cambiar = () => {
    nombre.value = store.moneda(st.moneda)?.nombre || "";
    const tags = todasTags();
    acC.setItems(tags, tags[0] || null); acD.setItems(tags, tags[0] || null);
    const c = store.cotizacionHoy(st.moneda);
    st.cotC = c?.compra || 0; st.cotD = c?.venta || 0;
    cotCEl.set(st.cotC); cotDEl.set(st.cotD); recalc();
  };
  const cmb = selectOf(monedas.map((m) => m.codigo), st.moneda, (v) => { st.moneda = v; cambiar(); });
  cambiar();

  async function aceptar() {
    err.hide();
    if (st.cred <= 0 && st.deb <= 0) return notif.warning("Campo requerido", "Ingrese al menos un importe mayor a cero.");
    if (!st.cuentaC || !st.cuentaD) return notif.warning("Selección incompleta", "Seleccione las cuentas crédito y débito.");
    const ok = await confirmar("Confirmar Crédito/Débito",
      `Crédito: ${st.cuentaC.label} +${fmtN(st.cred)} ${st.moneda}\nDébito: ${st.cuentaD.label} -${fmtN(st.deb)} ${st.moneda}\n\n¿Confirmar la operación?`, "Confirmar");
    if (!ok) return;
    const r = store.creditoDebito({
      cuentaCreditoId: st.cuentaC.id, cuentaDebitoId: st.cuentaD.id, monedaCredito: st.moneda, monedaDebito: st.moneda,
      montoCredito: st.cred, montoDebito: st.deb, cotizacion: 1, obs: st.obs.trim(),
    });
    if (!r.ok) { err.show(r.msg); notif.error("Operación rechazada", r.msg.split("\n")[0]); return; }
    notif.success("Crédito/Débito registrado", `Operación Nº ${r.codigo}`);
    win.close();
  }

  const sub = (l, cot, pesos) => h("div", { style: { display: "flex", flexDirection: "column", gap: "4px", marginLeft: "12px" } },
    h("div", { style: { display: "grid", gridTemplateColumns: "80px 1fr", alignItems: "center" } }, h("span", { class: "muted", style: { fontSize: "12px" } }, "Cotización"), cot),
    h("div", { style: { display: "grid", gridTemplateColumns: "80px 1fr", alignItems: "center" } }, h("span", { class: "muted", style: { fontSize: "12px" } }, "Pesos"), pesos));
  const importe = (imp, s) => h("div", { style: { display: "grid", gridTemplateColumns: "1fr 230px", marginBottom: "10px" } }, imp, s);
  const sepEl = () => h("div", { class: "sep", style: { gridColumn: "1 / -1" } });

  const win = openWindow({
    title: "Crédito/Débito", width: 580, height: 650,
    content: (w) => h("div", { class: "win-pad", style: { overflow: "auto" } },
      h("div", { style: { display: "grid", gridTemplateColumns: "110px 1fr", gap: "10px 0", alignItems: "center", margin: "6px 4px 0" } },
        lab("Moneda", true),
        h("div", { style: { display: "grid", gridTemplateColumns: "95px 1fr", gap: "8px" } }, cmb, nombre),
        sepEl(),
        lab("Crédito"), acC,
        h("div", { class: "lbl sec", style: { whiteSpace: "pre-line" } }, "Importe\ncrédito"), importe(impC, sub("c", cotCEl, pesosC)),
        sepEl(),
        lab("Débito"), acD,
        h("div", { class: "lbl sec", style: { whiteSpace: "pre-line" } }, "Importe\ndébito"), importe(impD, sub("d", cotDEl, pesosD)),
        sepEl(),
        lab("Observ.", true), h("input", { class: "input", oninput: (e) => (st.obs = e.target.value) })),
      h("div", { class: "spacer" }), err,
      h("div", { class: "win-footer" },
        h("button", { class: "btn primary w110", onclick: aceptar }, "Aceptar"),
        h("button", { class: "btn secondary w110", onclick: () => w.close() }, "Cancelar"))),
  });
}
