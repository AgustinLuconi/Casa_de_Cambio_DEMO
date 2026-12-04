// Utilidades de interfaz: DOM, ventanas modales, toasts, diálogos y controles de formulario.
import { fmtN, parseMonto, dayKey } from "./data.js";

// ── Constructor de DOM ───────────────────────────────────────
export function h(tag, attrs, ...kids) {
  const el = document.createElement(tag);
  if (attrs) {
    for (const [k, v] of Object.entries(attrs)) {
      if (v == null || v === false) continue;
      if (k === "class") el.className = v;
      else if (k === "style" && typeof v === "object") Object.assign(el.style, v);
      else if (k.startsWith("on") && typeof v === "function") el.addEventListener(k.slice(2).toLowerCase(), v);
      else if (k in el && k !== "list" && k !== "type") el[k] = v;
      else el.setAttribute(k, v === true ? "" : v);
    }
  }
  append(el, kids);
  return el;
}
function append(el, kids) {
  for (const k of kids.flat(Infinity)) {
    if (k == null || k === false) continue;
    el.append(k.nodeType ? k : document.createTextNode(String(k)));
  }
}
export const icon = (name, size = 18, color) =>
  h("span", { class: "icon", style: { width: size + "px", height: size + "px", color } },
    h("i", { class: `mdi mdi-${name}`, style: { fontSize: size + "px" } }));
export const clear = (el) => { el.replaceChildren(); return el; };
export const $ = (sel, root = document) => root.querySelector(sel);

export function fmtFecha(d, conHora = true) {
  const x = new Date(d);
  const p = (n) => String(n).padStart(2, "0");
  const f = `${p(x.getDate())}/${p(x.getMonth() + 1)}/${x.getFullYear()}`;
  return conHora ? `${f} ${p(x.getHours())}:${p(x.getMinutes())}` : f;
}
export const fmtHora = (d) => `${String(new Date(d).getHours()).padStart(2, "0")}:${String(new Date(d).getMinutes()).padStart(2, "0")}`;
export const colorSaldo = (n) => (n < 0 ? "#DC2626" : "#64748B");

// ── Descarga de CSV (datos ficticios de la demo) ─────────────
export function descargarCsv(nombre, filas) {
  const esc = (v) => {
    const s = String(v ?? "");
    return /[",\n;]/.test(s) ? `"${s.replace(/"/g, '""')}"` : s;
  };
  const csv = "﻿" + filas.map((f) => f.map(esc).join(",")).join("\r\n");
  const url = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8" }));
  const a = h("a", { href: url, download: nombre });
  document.body.append(a); a.click(); a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

// ── Notificaciones (toasts + historial) ──────────────────────
const historial = [];
const histListeners = new Set();
const TOAST = {
  success: { icon: "check-circle", color: "#238636" },
  error: { icon: "alert-circle", color: "#f85149" },
  warning: { icon: "alert", color: "#d29922" },
  info: { icon: "information", color: "#58a6ff" },
};
export const notif = {
  historial,
  onChange(fn) { histListeners.add(fn); return () => histListeners.delete(fn); },
  clear() { historial.length = 0; histListeners.forEach((f) => f()); },
  show(kind, title, message = "") {
    const t = TOAST[kind];
    historial.unshift({ kind, title, message, ts: new Date(), color: t.color });
    histListeners.forEach((f) => f());
    const box = $("#toasts");
    if (!box) return;
    const el = h("div", { class: "toast", role: "status" },
      h("div", { class: "ico", style: { background: t.color + "33" } }, icon(t.icon, 20, t.color)),
      h("div", { style: { flex: 1, minWidth: 0 } }, h("div", { class: "tt" }, title), message ? h("div", { class: "tm" }, message) : null),
      h("button", { class: "x", "aria-label": "Cerrar", onclick: () => close() }, icon("close", 16)));
    const close = () => { el.classList.add("out"); setTimeout(() => el.remove(), 200); };
    box.append(el);
    setTimeout(close, kind === "error" ? 7000 : 4500);
  },
  success: (t, m) => notif.show("success", t, m),
  error: (t, m) => notif.show("error", t, m),
  warning: (t, m) => notif.show("warning", t, m),
  info: (t, m) => notif.show("info", t, m),
};

// ── Ventanas modales ─────────────────────────────────────────
const stack = [];
export function openWindow({ title, width = 700, height = 500, content, dark = false, onClose, autoHeight = false }) {
  const layer = $("#windows");
  const scrim = h("div", { class: "win-scrim" });
  const x = h("button", { class: "win-x", "aria-label": "Cerrar", onclick: () => api.close() }, icon("close", 16));
  const bar = h("div", { class: "win-title" }, h("span", { class: "t" }, title), x);
  const body = h("div", { class: "win-body" });
  const win = h("div", { class: "win" + (dark ? " fixed-dark" : ""), role: "dialog", "aria-label": title }, bar, body);

  const vw = window.innerWidth, vh = window.innerHeight;
  const w = Math.min(width, vw - 24);
  const hh = autoHeight ? undefined : Math.min(height, vh - 24);
  win.style.width = w + "px";
  if (hh) win.style.height = hh + "px"; else win.style.maxHeight = vh - 24 + "px";
  const off = stack.length * 22;
  win.style.left = Math.max(8, (vw - w) / 2 + off) + "px";
  win.style.top = Math.max(8, ((vh - (hh || 560)) / 2) - 8 + off) + "px";

  // Arrastrar por la barra de título
  bar.addEventListener("pointerdown", (e) => {
    if (e.target.closest(".win-x") || window.innerWidth <= 900) return;
    const sx = e.clientX, sy = e.clientY, ox = win.offsetLeft, oy = win.offsetTop;
    bar.setPointerCapture(e.pointerId);
    const move = (ev) => {
      win.style.left = Math.min(Math.max(-w + 80, ox + ev.clientX - sx), window.innerWidth - 80) + "px";
      win.style.top = Math.min(Math.max(0, oy + ev.clientY - sy), window.innerHeight - 34) + "px";
    };
    const up = () => { bar.removeEventListener("pointermove", move); bar.removeEventListener("pointerup", up); };
    bar.addEventListener("pointermove", move); bar.addEventListener("pointerup", up);
  });

  const api = {
    el: win, body, closed: false,
    close(result) {
      if (api.closed) return;
      api.closed = true;
      stack.splice(stack.indexOf(api), 1);
      scrim.remove(); win.remove();
      onClose?.(result);
    },
  };
  layer.append(scrim, win);
  stack.push(api);
  const c = typeof content === "function" ? content(api) : content;
  if (c) body.append(c);
  setTimeout(() => body.querySelector("input:not([readonly]):not([type=checkbox]):not([type=date]),select")?.focus({ preventScroll: true }), 30);
  return api;
}
export const topWindow = () => stack[stack.length - 1];
export const hasOpenWindows = () => stack.length > 0;

document.addEventListener("keydown", (e) => {
  if (e.key === "Escape" && stack.length) {
    // Si hay un desplegable de autocompletar abierto, Escape solo lo cierra
    if (document.querySelector(".ac-list")) return;
    stack[stack.length - 1].close();
  }
});

// ── Diálogos ─────────────────────────────────────────────────
export function confirmar(title, message, okText = "Aceptar", { danger = false } = {}) {
  return new Promise((resolve) => {
    let done = false;
    const fin = (v) => { if (!done) { done = true; resolve(v); } };
    openWindow({
      title, width: 440, autoHeight: true, onClose: () => fin(false),
      content: (w) => h("div", null,
        h("div", { class: "dlg-msg" }, message),
        h("div", { class: "win-footer", style: { padding: "12px 16px 16px" } },
          h("button", { class: `btn ${danger ? "danger" : "primary"} sm`, style: { minWidth: "110px", height: "36px" }, onclick: () => { fin(true); w.close(); } }, okText),
          h("button", { class: "btn secondary sm", style: { minWidth: "110px", height: "36px" }, onclick: () => { fin(false); w.close(); } }, "Cancelar"))),
    });
    setTimeout(() => document.querySelector(".win:last-of-type .btn.primary, .win:last-of-type .btn.danger")?.focus(), 50);
  });
}
export function mensaje(title, message) {
  return new Promise((resolve) => {
    openWindow({
      title, width: 420, autoHeight: true, onClose: () => resolve(),
      content: (w) => h("div", null,
        h("div", { class: "dlg-msg" }, message),
        h("div", { class: "win-footer", style: { padding: "12px 16px 16px" } },
          h("button", { class: "btn primary sm", style: { minWidth: "110px", height: "36px" }, onclick: () => w.close() }, "Aceptar"))),
    });
  });
}

// ── Campo numérico (formato es-AR, como la app original) ─────
export function numInput({ value = 0, decimals = 2, onInput, readOnly = false, cls = "", placeholder, blankZero = false } = {}) {
  const el = h("input", { class: `input num ${cls}${readOnly ? " ro" : ""}`, type: "text", inputMode: "decimal", autocomplete: "off", placeholder });
  el.readOnly = readOnly;
  if (readOnly) el.tabIndex = -1;
  const show = (n) => (blankZero && !n ? "" : fmtN(n, decimals));
  el.value = show(value);
  el.dataset.decimals = decimals;
  if (!readOnly) {
    el.addEventListener("keydown", (e) => {
      if (e.ctrlKey || e.metaKey || e.key.length > 1) return;
      if (!/[0-9.,\-]/.test(e.key)) e.preventDefault();
    });
    el.addEventListener("input", () => onInput?.(parseMonto(el.value), el));
    el.addEventListener("focus", () => setTimeout(() => el.select(), 0));
    el.addEventListener("blur", () => { el.value = show(parseMonto(el.value)); });
  }
  el.set = (n) => { el.value = show(n); };
  el.num = () => parseMonto(el.value);
  return el;
}

// ── Autocompletado de cuentas (AutoCompleteBox) ──────────────
// items: [{id, label, sub}] — onSelect(item|null)
export function autocomplete({ items = [], value = null, cls = "", placeholder = "Buscar cuenta...", onSelect }) {
  let list = items, sel = value, idx = 0, box = null;
  const input = h("input", { class: `input ${cls}`, type: "text", placeholder, autocomplete: "off", role: "combobox" });
  const wrap = h("div", { class: "ac" }, input);
  const txt = (it) => (it ? it.label : "");
  input.value = txt(sel);

  const close = () => { box?.remove(); box = null; };
  const open = (filtro = "") => {
    close();
    const f = filtro.trim().toLowerCase();
    const res = list.filter((i) => !f || i.label.toLowerCase().includes(f) || String(i.id) === f);
    box = h("div", { class: "ac-list", role: "listbox" });
    if (!res.length) box.append(h("div", { class: "ac-empty" }, list.length ? "Sin coincidencias" : "Sin cuentas disponibles"));
    res.forEach((it, i) => box.append(h("div", {
      class: "ac-item" + (i === idx ? " sel" : ""), role: "option",
      onmousedown: (e) => { e.preventDefault(); pick(it); },
    }, h("span", null, it.label), it.sub ? h("small", null, it.sub) : null)));
    box._res = res;
    wrap.append(box);
  };
  const pick = (it) => { sel = it; input.value = txt(it); close(); onSelect?.(it); };

  input.addEventListener("focus", () => { input.select(); idx = 0; open(""); });
  input.addEventListener("input", () => { idx = 0; open(input.value); if (sel) { sel = null; onSelect?.(null); } });
  input.addEventListener("blur", () => {
    setTimeout(() => {
      close();
      if (!sel) { // si el texto coincide exactamente con una cuenta, se toma
        const m = list.find((i) => i.label.toLowerCase() === input.value.trim().toLowerCase());
        if (m) pick(m); else input.value = "";
      } else input.value = txt(sel);
    }, 0);
  });
  input.addEventListener("keydown", (e) => {
    if (!box) { if (e.key === "ArrowDown") open(input.value); return; }
    const n = box._res.length;
    if (e.key === "ArrowDown") { e.preventDefault(); idx = (idx + 1) % Math.max(n, 1); open(input.value); }
    else if (e.key === "ArrowUp") { e.preventDefault(); idx = (idx - 1 + n) % Math.max(n, 1); open(input.value); }
    else if (e.key === "Enter" && n) { e.preventDefault(); pick(box._res[idx]); }
    else if (e.key === "Escape") { e.stopPropagation(); close(); }
  });
  wrap.setItems = (it, selected = null) => { list = it; sel = selected; input.value = txt(sel); onSelect?.(sel); };
  wrap.value = () => sel;
  return wrap;
}

// ── Piezas de formulario ─────────────────────────────────────
export const selectOf = (opts, value, onChange, cls = "") => {
  const el = h("select", { class: `input ${cls}` });
  opts.forEach((o) => {
    const [v, l] = Array.isArray(o) ? o : [o, o];
    el.append(h("option", { value: v, selected: v === value }, l));
  });
  el.addEventListener("change", () => onChange?.(el.value));
  return el;
};
export const dateInput = (value, onChange, cls = "") => {
  const el = h("input", { class: `input ${cls}`, type: "date", value: dayKey(value || new Date()) });
  el.addEventListener("change", () => onChange?.(el.value ? new Date(el.value + "T00:00:00") : null));
  return el;
};
export const checkbox = (checked, onChange, label = "") => {
  const i = h("input", { type: "checkbox", checked: !!checked });
  i.addEventListener("change", () => onChange?.(i.checked));
  return h("label", { class: "check" }, i, label ? h("span", null, label) : null);
};
export const toggleSwitch = (checked, onChange) => {
  const i = h("input", { type: "checkbox", checked: !!checked });
  i.addEventListener("change", () => onChange?.(i.checked));
  return h("label", { class: "switch" }, i, h("span"));
};

// Tabla simple. cols: [{h, w, cls, cell(row)}]
export function table(cols, rows, { cls = "", empty = "Sin datos", groupBy } = {}) {
  const thead = h("thead", null, h("tr", null, cols.map((c) => h("th", { class: c.cls || "", style: c.w ? { width: c.w } : null }, c.h))));
  const tbody = h("tbody");
  let lastG = null;
  if (!rows.length) tbody.append(h("tr", null, h("td", { colSpan: cols.length, class: "empty-note" }, empty)));
  rows.forEach((r) => {
    if (groupBy) {
      const g = groupBy(r);
      if (g !== lastG) { tbody.append(h("tr", { class: "group" }, h("td", { colSpan: cols.length }, g))); lastG = g; }
    }
    tbody.append(h("tr", null, cols.map((c) => {
      const v = c.cell(r);
      return h("td", { class: c.cls || "", title: c.tip ? c.tip(r) : null }, v);
    })));
  });
  return h("div", { class: "grid-wrap" }, h("table", { class: `grid ${cls}` }, thead, tbody));
}

// Etiqueta de cuenta para los autocompletar: "NOMBRE" con el tipo como detalle
export function tagsDeCuentas(cuentas) {
  return cuentas.map((c) => ({ id: c.id, label: c.nombre, sub: c.tipo, cuenta: c }));
}
