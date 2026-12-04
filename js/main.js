// Shell de la aplicación: header/toolbar, sidebar, grilla de cuentas y atajos de teclado.
import { store, fmtN } from "./data.js";
import { h, icon, clear, $, notif, confirmar, hasOpenWindows, selectOf, checkbox, descargarCsv, fmtHora, colorSaldo } from "./ui.js";
import { mostrarLogin, abrirMiCuenta } from "./views/auth.js";
import { abrirCompraVenta, abrirArbitraje, abrirCreditoDebito } from "./views/operaciones.js";
import { abrirArqueo, abrirMovimientos, abrirCierreCaja, abrirDetalleCuenta } from "./views/auditoria.js";
import { abrirReportes, abrirPosicionDiaria, abrirConfiguracion, abrirCuentaForm } from "./views/sistema.js";

const VERSION = "1.6.4";
const root = $("#app");
let unsub = null;

function iniciar() {
  unsub?.(); unsub = null;
  mostrarLogin(root, mostrarApp);
}

function mostrarApp() {
  clear(root);
  store.reset(); // cada ingreso arranca con datos frescos
  const f = { texto: "", tipo: "Todos los Tipos", moneda: "Todas las Monedas", deuda: false };
  const refs = {};

  // ── Acciones ──
  const dis = () => store.diaCerrado;
  const acc = {
    arbitraje: () => !dis() && abrirArbitraje(),
    cuentas: () => { $(".main")?.scrollIntoView?.(); refs.buscar?.focus(); },
    compra: () => !dis() && abrirCompraVenta(true),
    venta: () => !dis() && abrirCompraVenta(false),
    cd: () => !dis() && abrirCreditoDebito(),
    arqueo: abrirArqueo, movimientos: abrirMovimientos, cierre: abrirCierreCaja,
  };
  const tbtn = (key, label, color, fn, needsOpen = false, title = "") => {
    const b = h("button", { class: "toolbar-btn", title: title || label, onclick: fn, "data-open": needsOpen ? "1" : null },
      h("span", { class: "fkey", style: { color } }, key), h("span", null, label));
    return b;
  };
  const sbtn = (ic, label, fn, needsOpen = false, active = false) =>
    h("button", { class: "side-btn" + (active ? " active" : ""), onclick: fn, "data-open": needsOpen ? "1" : null },
      icon(ic, 18), h("span", { class: "t" }, label));

  // ── Header ──
  const badge = h("span", { class: "bell-badge hidden" }, "0");
  const bell = h("button", { class: "toolbar-btn", style: { position: "relative" }, title: "Historial de notificaciones", onclick: () => togglePanel() }, icon("bell", 16), badge);
  const header = h("div", { class: "app-header" },
    h("div", { class: "toolbar" },
      tbtn("F1", "Compra / Venta", "var(--accent)", acc.arbitraje, true, "Compra/Venta (F1)"),
      tbtn("F2", "Cuentas", "var(--accent)", acc.cuentas, false, "Cuentas (F2)"),
      tbtn("F3", "Compra", "var(--success)", acc.compra, true, "Compra (F3)"),
      tbtn("F4", "Venta", "var(--danger)", acc.venta, true, "Venta (F4)"),
      tbtn("F5", "Créd/Déb", "var(--warning)", acc.cd, true, "Crédito/Débito (F5)"),
      tbtn("F6", "Arqueo", "var(--accent)", acc.arqueo, false, "Arqueo (F6)"),
      tbtn("F7", "Movimientos", "var(--accent)", acc.movimientos, false, "Movimientos (F7)"),
      tbtn("F8", "Cierre", "var(--warning)", acc.cierre, false, "Cierre de Caja (F8)")),
    h("div", { class: "row", style: { gap: "10px" } },
      h("button", { class: "toolbar-btn", title: "Mi Cuenta", onclick: () => abrirMiCuenta({ onLogout: iniciar }) }, icon("account-circle", 16, "var(--accent)"), h("span", null, "Mi Cuenta")),
      bell));

  // ── Sidebar ──
  const sidebar = h("div", { class: "sidebar" },
    h("div", { class: "side-label" }, "PRINCIPAL"), sbtn("bank", "Cuentas", acc.cuentas, false, true),
    h("div", { class: "side-label" }, "OPERACIONES"),
    sbtn("cart-arrow-down", "Compra (F3)", acc.compra, true), sbtn("cart-arrow-up", "Venta (F4)", acc.venta, true),
    sbtn("swap-horizontal-bold", "Compra / Venta", acc.arbitraje, true), sbtn("swap-horizontal", "Crédito/Débito (F5)", acc.cd, true),
    h("div", { class: "side-label" }, "AUDITORÍA"),
    sbtn("calculator", "Arqueo (F6)", acc.arqueo), sbtn("history", "Movimientos (F7)", acc.movimientos), sbtn("cash-register", "Cierre de Caja (F8)", acc.cierre),
    h("div", { class: "side-label" }, "SISTEMA"),
    sbtn("chart-line", "Reportes", abrirReportes), sbtn("currency-usd", "Posición Diaria", abrirPosicionDiaria), sbtn("cog", "Configuración", abrirConfiguracion));

  // ── Área principal ──
  const gridBox = h("div", { style: { flex: 1, minHeight: 0, display: "flex", flexDirection: "column" } });
  refs.buscar = h("input", { class: "input", style: { width: "250px" }, placeholder: "Buscar por ID o Nombre...", oninput: (e) => { f.texto = e.target.value; pintarGrid(); } });
  const monedasFiltro = () => ["Todas las Monedas", ...store.monedas().map((m) => m.codigo)];
  const selMon = h("div", { style: { minWidth: "170px" } });
  const pintarMon = () => selMon.replaceChildren(selectOf(monedasFiltro(), f.moneda, (v) => { f.moneda = v; pintarGrid(); }));
  const selTipo = selectOf(["Todos los Tipos", "Efectivo", "Banco", "Cliente", "Proveedor"], f.tipo, (v) => { f.tipo = v; pintarGrid(); });
  const chkDeuda = checkbox(false, (v) => { f.deuda = v; pintarGrid(); }, "Solo con deuda");
  chkDeuda.title = "Mostrar solo cuentas con al menos una moneda en saldo negativo";
  const limpiar = h("button", { class: "icon-btn", style: { background: "var(--hover)", border: "1px solid var(--border)", padding: "8px" }, title: "Limpiar filtros", onclick: () => {
    Object.assign(f, { texto: "", tipo: "Todos los Tipos", moneda: "Todas las Monedas", deuda: false });
    refs.buscar.value = ""; selTipo.value = f.tipo; pintarMon(); chkDeuda.querySelector("input").checked = false; pintarGrid();
  } }, icon("refresh", 16, "var(--text-2)"));
  selTipo.style.minWidth = "150px";

  const footCount = h("b", { style: { color: "var(--text)" } }, "0");
  const footCerrado = h("span", { class: "badge-cerrado hidden" }, icon("lock", 12, "var(--danger)"), "DÍA CERRADO");

  const GRUPOS = { Efectivo: ["CUENTAS EFECTIVO", 0], Cliente: ["CUENTAS CLIENTE", 1] };
  const grupo = (c) => GRUPOS[c.tipo]?.[0] || "GENERALES";
  const orden = (c) => GRUPOS[c.tipo]?.[1] ?? 2;

  function pintarGrid() {
    const q = f.texto.trim().toLowerCase();
    const todas = store.cuentas().map((c) => ({ c, saldos: store.saldosDe(c) }));
    footCount.textContent = String(todas.length);
    const rows = todas.filter(({ c, saldos }) =>
      (!q || String(c.id).includes(q) || c.nombre.toLowerCase().includes(q)) &&
      (f.tipo === "Todos los Tipos" || c.tipo === f.tipo) &&
      (f.moneda === "Todas las Monedas" || saldos.some((s) => s.moneda === f.moneda)) &&
      (!f.deuda || saldos.some((s) => s.saldo < 0))).sort((a, b) => orden(a.c) - orden(b.c) || a.c.id - b.c.id);

    const tbody = h("tbody");
    if (!rows.length) tbody.append(h("tr", null, h("td", { colSpan: 5, class: "empty-note" }, "No hay cuentas que coincidan con los filtros.")));
    let last = null;
    rows.forEach(({ c, saldos }) => {
      const g = grupo(c);
      if (g !== last) { tbody.append(h("tr", { class: "group" }, h("td", { colSpan: 5 }, g))); last = g; }
      tbody.append(h("tr", null,
        h("td", null, c.id), h("td", { style: { fontWeight: 600 } }, c.nombre), h("td", null, c.tipo),
        h("td", null, saldos.length
          ? h("div", { class: "saldos-cell" }, saldos.map((s) => h("div", { class: "saldo-item" }, h("span", { class: "mon" }, `[${s.moneda}]`), h("span", { style: { color: colorSaldo(s.saldo) } }, fmtN(s.saldo)))))
          : h("span", { class: "sin-saldos" }, "Sin saldos")),
        h("td", null, h("div", { class: "row", style: { gap: "10px", justifyContent: "center" } },
          h("button", { class: "act-btn act-detalle", title: "Ver todos los saldos de esta cuenta", onclick: () => abrirDetalleCuenta(c.id) }, icon("eye", 13, "var(--success)"), "Detalles"),
          h("button", { class: "icon-btn", title: "Editar Cuenta", onclick: () => abrirCuentaForm(c.id) }, icon("pencil", 15, "var(--accent)")),
          h("button", { class: "icon-btn", title: "Eliminar Cuenta", onclick: async () => {
            const ok = await confirmar("Eliminar Cuenta", `¿Está seguro que desea eliminar la cuenta "${c.nombre}"?\nEsta acción no se puede deshacer.`, "Eliminar", { danger: true });
            if (!ok) return;
            const r = store.eliminarCuenta(c.id);
            r.ok ? notif.success("Éxito", `La cuenta "${c.nombre}" fue eliminada.`) : notif.error("Error", r.msg);
          } }, icon("delete", 15, "var(--danger)"))))));
    });
    gridBox.replaceChildren(h("div", { class: "grid-wrap", style: { flex: 1 } }, h("table", { class: "grid" },
      h("thead", null, h("tr", null, h("th", { style: { width: "60px" } }, "ID"), h("th", { style: { width: "190px" } }, "CUENTA"), h("th", { style: { width: "95px" } }, "TIPO"), h("th", null, "SALDOS"), h("th", { style: { width: "205px" } }, ""))), tbody)));
  }

  const main = h("div", { class: "main" },
    h("div", { class: "main-title" }, h("h1", null, "Cuentas Overview"), h("div", { class: "spacer" }),
      h("div", { class: "row", style: { gap: "10px" } },
        h("button", { class: "btn primary", style: { padding: "8px 14px", fontSize: "13px" }, onclick: () => abrirCuentaForm() }, icon("plus", 16), "Nueva Cuenta"),
        h("button", { class: "btn secondary", style: { padding: "8px 14px", fontSize: "13px" }, onclick: () => {
          descargarCsv("cuentas.csv", [["ID", "Cuenta", "Tipo", "Saldos"], ...store.cuentas().map((c) => [c.id, c.nombre, c.tipo, store.saldosDe(c).map((s) => `${s.moneda}: ${fmtN(s.saldo)}`).join("  |  ") || "Sin saldos"])]);
          notif.success("Exportación lista", "Se descargó cuentas.csv");
        } }, icon("download", 16), "Exportar"))),
    h("div", { class: "card filters" }, refs.buscar, selTipo, selMon, chkDeuda, limpiar), gridBox);

  const footer = h("div", { class: "app-footer" }, h("span", null, `Sistema v${VERSION} · demo`), h("span", null, "Server: Demo (en el navegador)"), footCerrado,
    h("div", { class: "spacer" }), h("span", null, "Cuentas:"), footCount);

  // ── Historial de notificaciones ──
  let panel = null;
  const pintarPanel = () => {
    if (!panel) return;
    const lista = h("div", { style: { overflow: "auto", maxHeight: "400px" } },
      notif.historial.length ? notif.historial.map((n) => h("div", { class: "hist-item" }, h("div", { class: "bar", style: { background: n.color } }),
        h("div", { style: { flex: 1, minWidth: 0 } }, h("div", { class: "row" }, h("b", { style: { fontSize: "12px", flex: 1 } }, n.title), h("span", { class: "muted", style: { fontSize: "10px" } }, fmtHora(n.ts))),
          n.message ? h("div", { class: "muted", style: { fontSize: "11px", whiteSpace: "pre-line" } }, n.message) : null)))
        : h("div", { class: "muted", style: { fontSize: "12px", textAlign: "center", margin: "12px 0 4px" } }, "Sin notificaciones recientes"));
    clear(panel).append(h("div", { class: "row", style: { marginBottom: "12px" } }, h("b", { style: { fontSize: "14px", flex: 1 } }, "Historial de Notificaciones"),
      h("button", { class: "btn secondary sm", style: { padding: "4px 8px", fontSize: "11px" }, onclick: () => notif.clear() }, "Limpiar")), lista);
  };
  const togglePanel = () => {
    if (panel) { panel.remove(); panel = null; return; }
    panel = h("div", { class: "hist-panel" }); shell.append(panel); pintarPanel();
  };

  const shell = h("div", { class: "shell" }, header, h("div", { class: "app-body" }, sidebar, main), footer);
  root.append(
    h("div", { class: "demo-bar" }, h("b", null, "DEMO"), h("span", null, "Interactiva · datos ficticios · todo ocurre en tu navegador, sin servidor ni base de datos"),
      h("button", { onclick: async () => { if (await confirmar("Reiniciar datos", "Se restablecerán las cuentas y operaciones de ejemplo.", "Reiniciar")) { store.reset(); notif.info("Datos reiniciados", "La demo volvió a su estado inicial."); } } }, "Reiniciar datos")),
    h("div", { class: "mobile-note" }, "Esta demo está pensada para pantallas de escritorio; en móvil se ve reducida."),
    shell);

  // ── Reactividad ──
  const refrescar = () => {
    const cerrado = dis();
    shell.querySelectorAll("[data-open]").forEach((b) => { b.disabled = cerrado; });
    footCerrado.classList.toggle("hidden", !cerrado);
    pintarMon(); pintarGrid();
  };
  unsub = store.on(refrescar);
  const offN = notif.onChange(() => {
    const n = notif.historial.length;
    badge.textContent = n > 9 ? "9+" : String(n); badge.classList.toggle("hidden", n === 0);
    pintarPanel();
  });
  const prev = unsub; unsub = () => { prev(); offN(); };
  refrescar();
  notif.clear();

  // Atajos F1–F8 (solo si no hay ventanas abiertas)
  keyHandler = (e) => {
    if (hasOpenWindows() || !$(".shell")) return;
    const map = { F1: acc.arbitraje, F2: acc.cuentas, F3: acc.compra, F4: acc.venta, F5: acc.cd, F6: acc.arqueo, F7: acc.movimientos, F8: acc.cierre };
    if (map[e.key]) { e.preventDefault(); map[e.key](); }
  };
}
let keyHandler = null;
document.addEventListener("keydown", (e) => keyHandler?.(e));

// Cerrar el panel de historial al hacer clic fuera
document.addEventListener("mousedown", (e) => {
  const p = $(".hist-panel");
  if (p && !p.contains(e.target) && !e.target.closest(".toolbar-btn")) p.remove();
});

iniciar();
