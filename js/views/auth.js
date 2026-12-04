// Login, registro, recuperación de contraseña y "Mi Cuenta".
// Todo simulado: no se valida contra ningún servidor ni se envían correos.
import { h, icon, openWindow, notif, clear } from "../ui.js";

export const perfil = {
  username: "demo",
  nombreCompleto: "Usuario Demo",
  email: "demo@ejemplo.com",
  creado: new Date(new Date().getFullYear(), 0, 15),
};

const field = (ic, input) => h("div", { class: "field" }, icon(ic, 18), input);
const pause = (ms) => new Promise((r) => setTimeout(r, ms));

export function mostrarLogin(root, onLogin) {
  clear(root);
  const user = h("input", { type: "text", placeholder: "Usuario o correo electrónico", value: "demo", autocomplete: "off", spellcheck: false });
  const pass = h("input", { type: "password", placeholder: "Contraseña", value: "demo", autocomplete: "off" });
  const err = h("div", { class: "err hidden" });
  const status = h("div", { class: "small hidden" }, "Conectando...");
  const btn = h("button", { class: "btn-main", type: "submit" }, h("span", null, "Iniciar sesión"), icon("arrow-right", 18));

  const submit = async (e) => {
    e.preventDefault();
    err.classList.add("hidden");
    if (!user.value.trim() || !pass.value) {
      err.textContent = "Ingrese usuario y contraseña.";
      err.classList.remove("hidden");
      return;
    }
    btn.disabled = true; status.classList.remove("hidden");
    await pause(650);
    perfil.username = user.value.trim().includes("@") ? user.value.trim().split("@")[0] : user.value.trim();
    onLogin();
  };

  root.append(h("div", { class: "auth" },
    h("form", { class: "auth-card", onsubmit: submit },
      h("div", { class: "auth-head" }, h("img", { src: "assets/login_header.jpg", alt: "" })),
      h("div", { class: "auth-body" },
        h("div", { class: "auth-logo" }, icon("currency-usd", 28)),
        h("h1", null, "Casa de Cambio"),
        h("div", { class: "sub" }, "Sistema de Gestión de Divisas"),
        h("div", { class: "demo-hint" }, "Demo interactiva — ingresá con ", h("b", null, "cualquier usuario y contraseña"), " (ya están cargados)."),
        h("div", null, h("label", null, "Usuario"), field("account-outline", user)),
        h("div", null, h("label", null, "Contraseña"), field("lock-outline", pass)),
        err, btn, status,
        h("div", { class: "small", style: { marginTop: "2px" } },
          h("button", { class: "linkbtn", type: "button", onclick: () => mostrarRecuperar(root, onLogin) }, "¿Olvidaste tu contraseña?")),
        h("div", { class: "small" }, "¿No tenés cuenta? ",
          h("button", { class: "linkbtn", type: "button", onclick: () => mostrarRegistro(root, onLogin) }, "Registrate"))))));
  setTimeout(() => btn.focus(), 50);
}

function tarjeta(root, onLogin, { titulo, sub, campos, cta, onSubmit }) {
  clear(root);
  const msg = h("div", { class: "err hidden" });
  const ok = h("div", { class: "ok hidden" });
  const btn = h("button", { class: "btn-main", type: "submit" }, h("span", null, cta), icon("arrow-right", 18));
  const form = h("form", {
    class: "auth-card",
    onsubmit: async (e) => {
      e.preventDefault();
      msg.classList.add("hidden"); ok.classList.add("hidden");
      const res = onSubmit();
      if (res.error) { msg.textContent = res.error; msg.classList.remove("hidden"); return; }
      btn.disabled = true;
      await pause(600);
      ok.textContent = res.ok; ok.classList.remove("hidden");
      await pause(1300);
      mostrarLogin(root, onLogin);
    },
  },
  h("div", { class: "auth-head", style: { height: "90px" } }, h("img", { src: "assets/login_header.jpg", alt: "" })),
  h("div", { class: "auth-body" },
    h("div", { class: "auth-logo" }, icon("currency-usd", 28)),
    h("h1", { style: { fontSize: "22px" } }, titulo),
    h("div", { class: "sub" }, sub),
    campos.map(([label, input]) => h("div", null, h("label", null, label), h("div", { class: "field" }, input))),
    msg, ok, btn,
    h("div", { class: "small" }, h("button", { class: "linkbtn", type: "button", onclick: () => mostrarLogin(root, onLogin) }, "← Volver a iniciar sesión"))));
  root.append(h("div", { class: "auth" }, form));
}

export function mostrarRegistro(root, onLogin) {
  const i = (type, ph) => h("input", { type, placeholder: ph, class: "plain", autocomplete: "off" });
  const nombre = i("text", "Nombre completo"), usuario = i("text", "Usuario"), email = i("email", "correo@ejemplo.com");
  const p1 = i("password", "Contraseña"), p2 = i("password", "Repetir contraseña");
  tarjeta(root, onLogin, {
    titulo: "Crear cuenta", sub: "Registro de nuevo usuario", cta: "Registrarme",
    campos: [["Nombre completo", nombre], ["Usuario", usuario], ["Email", email], ["Contraseña", p1], ["Confirmar contraseña", p2]],
    onSubmit() {
      if (!nombre.value.trim() || !usuario.value.trim() || !email.value.trim()) return { error: "Completá todos los campos." };
      if (!/^\S+@\S+\.\S+$/.test(email.value)) return { error: "El email no es válido." };
      if (p1.value.length < 6) return { error: "La contraseña debe tener al menos 6 caracteres." };
      if (p1.value !== p2.value) return { error: "Las contraseñas no coinciden." };
      return { ok: "✓ Registro simulado. En la demo no se crean usuarios reales ni se envían correos." };
    },
  });
}

export function mostrarRecuperar(root, onLogin) {
  const email = h("input", { type: "email", placeholder: "correo@ejemplo.com", class: "plain", autocomplete: "off" });
  tarjeta(root, onLogin, {
    titulo: "Recuperar contraseña", sub: "Te enviaremos un enlace para restablecerla", cta: "Enviar enlace",
    campos: [["Email", email]],
    onSubmit() {
      if (!/^\S+@\S+\.\S+$/.test(email.value)) return { error: "Ingresá un email válido." };
      return { ok: "✓ Simulado: en la demo no se envía ningún correo." };
    },
  });
}

// ── Mi Cuenta ────────────────────────────────────────────────
export function abrirMiCuenta({ onLogout, onSaved }) {
  openWindow({
    title: "Mi Cuenta", width: 520, height: 720, dark: true,
    content: (w) => {
      const st = { nombre: perfil.nombreCompleto, email: perfil.email };
      const inp = (v, on, type = "text") => {
        const el = h("input", { type, value: v ?? "", autocomplete: "off", style: inputStyle });
        el.addEventListener("input", () => on(el.value));
        el.addEventListener("focus", () => (el.style.borderColor = "#13a4ec"));
        el.addEventListener("blur", () => (el.style.borderColor = "#233c4a"));
        return el;
      };
      const lbl = (t) => h("div", { style: { color: "#94A3B8", fontSize: "12px", marginBottom: "6px" } }, t);
      const msgPerfil = h("div", { style: { fontSize: "12px", display: "none" } });
      const msgPass = h("div", { style: { fontSize: "12px", display: "none" } });
      const show = (el, text, ok) => { el.textContent = text; el.style.display = "block"; el.style.color = ok ? "#4ade80" : "#ef4444"; };
      const pw = { a: "", n: "", c: "" };
      const nombreHeader = h("div", { style: { fontSize: "17px", fontWeight: 700, color: "#fff" } }, perfil.nombreCompleto);
      const mainBtn = (t, ic, fn) => h("button", {
        style: "height:44px;border-radius:10px;background:#13a4ec;color:#fff;border:0;font-weight:600;font-size:14px;cursor:pointer;display:flex;align-items:center;justify-content:center;gap:8px;width:100%",
        onclick: fn,
      }, t, icon(ic, 18));

      return h("div", { style: { background: "#14232b", color: "#fff", minHeight: "100%" } },
        h("div", { class: "mi-cuenta-head" },
          h("div", { class: "av" }, icon("account-circle", 36)),
          h("div", null, nombreHeader, h("div", { style: { fontSize: "12px", color: "#64748B", marginTop: "4px" } }, perfil.username))),
        h("div", { class: "mi-cuenta-body" },
          h("div", { style: { display: "flex", flexDirection: "column", gap: "14px" } },
            h("div", { style: { fontSize: "13px", fontWeight: 600, color: "#CBD5E1" } }, "Información de Perfil"),
            h("div", null, lbl("Nombre Completo"), inp(st.nombre, (v) => (st.nombre = v))),
            h("div", null, lbl("Email"), inp(st.email, (v) => (st.email = v))),
            h("div", { style: { fontSize: "12px", color: "#4ade80" } }, "✓ Email confirmado"),
            h("div", { style: { fontSize: "12px", color: "#64748B" } }, "Miembro desde: ", perfil.creado.toLocaleDateString("es-AR", { day: "2-digit", month: "long", year: "numeric" })),
            msgPerfil,
            mainBtn("Guardar cambios", "arrow-right", () => {
              if (!st.nombre.trim()) return show(msgPerfil, "El nombre no puede estar vacío.", false);
              if (!/^\S+@\S+\.\S+$/.test(st.email)) return show(msgPerfil, "El email no es válido.", false);
              perfil.nombreCompleto = st.nombre.trim(); perfil.email = st.email.trim();
              nombreHeader.textContent = perfil.nombreCompleto;
              show(msgPerfil, "Perfil actualizado.", true);
              onSaved?.();
            })),
          h("div", { style: { height: "1px", background: "#1e3441" } }),
          h("div", { style: { display: "flex", flexDirection: "column", gap: "14px" } },
            h("div", { style: { fontSize: "13px", fontWeight: 600, color: "#CBD5E1" } }, "Cambiar Contraseña"),
            h("div", null, lbl("Contraseña actual"), inp("", (v) => (pw.a = v), "password")),
            h("div", null, lbl("Nueva contraseña"), inp("", (v) => (pw.n = v), "password")),
            h("div", null, lbl("Confirmar nueva contraseña"), inp("", (v) => (pw.c = v), "password")),
            msgPass,
            h("button", {
              style: "height:44px;border-radius:10px;background:transparent;border:1px solid #13a4ec;color:#13a4ec;font-weight:600;font-size:14px;cursor:pointer;display:flex;align-items:center;justify-content:center;gap:8px;width:100%",
              onclick: () => {
                if (!pw.a) return show(msgPass, "Ingrese su contraseña actual.", false);
                if (pw.n.length < 6) return show(msgPass, "La nueva contraseña debe tener al menos 6 caracteres.", false);
                if (pw.n !== pw.c) return show(msgPass, "Las contraseñas no coinciden.", false);
                show(msgPass, "Contraseña actualizada (simulado).", true);
              },
            }, "Cambiar contraseña", icon("lock-outline", 18))),
        ),
        h("div", { class: "logout-box" },
          h("button", { class: "logout-btn", onclick: () => { w.close(); onLogout(); } }, "Cerrar sesión", icon("logout-variant", 18))));
    },
  });
}
const inputStyle = "width:100%;height:44px;background:#0c151a;color:#fff;border:1px solid #233c4a;border-radius:10px;padding:10px 12px;outline:none";
