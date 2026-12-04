# Treasury ERP — Demo interactiva

Demo web de un sistema de gestión para **casas de cambio**: cuentas multi‑moneda, operaciones de compra/venta de divisas, crédito/débito, arqueo de caja, cierre diario y reportes.

> **Todo corre en el navegador.** No hay servidor, base de datos, credenciales ni conexión a ningún sistema real. Los datos son ficticios y se reinician al recargar la página.

Es una réplica visual y funcional de una aplicación de escritorio en producción; este repositorio contiene **únicamente la demo**.

## Qué se puede probar

| Pantalla | Atajo | Qué hace |
|---|---|---|
| Cuentas | F2 | Listado agrupado (Efectivo / Cliente / Generales), filtros, alta, edición, baja y detalle con conciliación |
| Compra / Venta | F3 / F4 | Cálculo de pesos y vuelto en vivo, cotización del día, advertencias (cotización inusual, venta bajo PPP, monto alto) |
| Compra / Venta simultánea | F1 | Dos operaciones en una sola confirmación, atómicas (si una falla, se revierte todo) |
| Crédito / Débito | F5 | Transferencias entre cuentas con espejo de importes |
| Arqueo | F6 | Conteo físico de efectivo; las diferencias generan ajustes de sobrante/faltante |
| Movimientos | F7 | Libro de movimientos y operaciones, filtros, exportación CSV y anulación de operaciones |
| Cierre de caja | F8 | Resumen del día, generar cierre y cerrar definitivamente (bloquea operar) |
| Reportes, Posición Diaria | — | Reportes por fecha/saldos y ganancia diaria en USD con cotizaciones editables |
| Configuración | — | Tema oscuro/claro, límites de deuda, ABM de monedas y cotizaciones del día |

Reglas de negocio implementadas en `js/data.js`: partida doble por operación, saldos negativos sólo permitidos donde corresponde (las cajas de efectivo no pueden quedar en negativo; los clientes respetan su límite de deuda), cálculo de PPP (precio promedio ponderado), redondeo a 2 decimales (5 en cotizaciones) y bloqueo total cuando el día está cerrado.

Para entrar al login sirve **cualquier usuario y contraseña** (ya vienen precargados).

## Ejecutar localmente

Son archivos estáticos (HTML + CSS + JS con módulos ES), sin paso de compilación ni dependencias. Los módulos ES requieren servirse por HTTP (no abrir el `index.html` con doble clic):

```bash
# cualquiera de estas opciones
python3 -m http.server 8080
npx serve .
```

Luego abrir <http://localhost:8080>.

## Publicar / integrar en un portfolio

- **GitHub Pages**: Settings → Pages → *Deploy from a branch* → `main` / `(root)`.
- **Netlify / Vercel / Cloudflare Pages**: importar el repo, sin comando de build y con directorio de salida `/`.
- **Embeber en el portfolio**: `<iframe src="https://TU-USUARIO.github.io/NOMBRE-REPO/" style="width:100%;height:80vh;border:0" loading="lazy"></iframe>`

Está pensado para pantallas de escritorio (ventana mínima recomendada: 960 px de ancho); en móvil se adapta de forma reducida.

## Estructura

```
index.html
css/styles.css          # tema oscuro/claro, componentes
js/data.js              # datos ficticios + reglas contables (en memoria)
js/ui.js                # helpers de DOM, ventanas modales, toasts, autocompletar
js/main.js              # shell: toolbar, sidebar, grilla de cuentas, atajos
js/views/*.js           # pantallas (auth, operaciones, auditoría, sistema)
assets/                 # fuentes Inter, íconos Material Design y una imagen decorativa
```

## Código de referencia (Avalonia / .NET)

La carpeta [`avalonia/`](avalonia/) contiene la **arquitectura real** de la aplicación de escritorio (C# · .NET 8 · Avalonia · MVVM, vistas XAML, servicios tras interfaces), con servicios en memoria y datos ficticios. Sirve para ver cómo está hecho el código; la demo para probar en el navegador es la versión HTML/CSS/JS de este directorio.

## Créditos

Íconos: [Material Design Icons](https://pictogrammers.com/library/mdi/) (Apache‑2.0). Tipografía: [Inter](https://rsms.me/inter/) (SIL OFL 1.1).
