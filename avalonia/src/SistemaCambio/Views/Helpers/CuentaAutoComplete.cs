using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using CasaCambio.Shared.DTOs;
using SistemaCambio.ViewModels.Models;

namespace SistemaCambio.Views.Helpers
{
    /// <summary>
    /// Configura un AutoCompleteBox como selector híbrido de cuenta:
    /// clic despliega la lista completa, tipear filtra por nombre (case-insensitive).
    /// Al presionar Enter, si hay texto que se asemeja a una cuenta, se autocompleta el nombre
    /// y se confirma la selección; un segundo Enter avanza al siguiente campo.
    /// La última selección válida se guarda en acb.Tag para recuperación defensiva.
    /// </summary>
    public static class CuentaAutoComplete
    {
        private static readonly char[] SeparadoresPalabras = [' ', '-', '_', '/', '.'];

        public static void Configurar(AutoCompleteBox acb, Action<CuentaMonedaTag?>? alSeleccionar = null)
        {
            acb.MinimumPrefixLength = 0;
            acb.MinimumPopulateDelay = TimeSpan.Zero;
            acb.IsTextCompletionEnabled = false;
            // Asignar ItemFilter fuerza FilterMode = Custom automáticamente
            acb.ItemFilter = (search, item) => Filtrar(acb, search, item);

            // Clic sobre el texto => abrir lista completa.
            // Se restringe al PART_TextBox para no reabrir cuando el clic
            // viene del ListBox del popup (el evento burbujea desde el PopupRoot).
            acb.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
            {
                if (e.Source is Avalonia.Visual v &&
                    v.FindAncestorOfType<TextBox>(includeSelf: true) is { Name: "PART_TextBox" } tb)
                {
                    // El clic deja el cursor en medio del nombre ya elegido: tipear ahí da
                    // "BOFA caSHELBY", que no coincide con nada y vacía la lista. Si no hay
                    // texto tipeado pendiente ni una selección hecha arrastrando, se selecciona
                    // todo para que lo tipeado reemplace el nombre y filtre (como al entrar con Tab).
                    if (tb.SelectionStart == tb.SelectionEnd && !TieneTextoPendiente(acb))
                        tb.SelectAll();
                    AbrirDropDown(acb);
                }
            }, RoutingStrategies.Bubble, handledEventsToo: true);

            // Manejo de Enter para autocompletar la cuenta cuando el texto se asemeja
            acb.AddHandler(InputElement.KeyDownEvent, (sender, e) =>
            {
                if (e.Key != Key.Enter) return;

                // 1. Si el usuario ya seleccionó un ítem en el desplegable (ej. navegó con flechas)
                if (acb.SelectedItem is CuentaMonedaTag seleccionado &&
                    (acb.IsDropDownOpen || string.Equals(seleccionado.NombreCuenta, acb.Text?.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    Seleccionar(acb, seleccionado);
                    acb.IsDropDownOpen = false;
                    alSeleccionar?.Invoke(seleccionado);
                    e.Handled = true;
                    return;
                }

                // 2. Si hay texto tipeado que se asemeja a una cuenta
                var match = BuscarMejorCoincidencia(acb.ItemsSource as IEnumerable<CuentaMonedaTag>, acb.Text);
                if (match is not null)
                {
                    Seleccionar(acb, match);
                    acb.IsDropDownOpen = false;
                    alSeleccionar?.Invoke(match);
                    e.Handled = true;
                    return;
                }

                // 3. Si el desplegable está abierto sin coincidencia o ya completado, cerrarlo
                if (acb.IsDropDownOpen)
                {
                    acb.IsDropDownOpen = false;
                    e.Handled = true;
                    return;
                }
            }, RoutingStrategies.Tunnel);

            // Recordar la última selección confirmada
            acb.SelectionChanged += (_, _) =>
            {
                if (acb.SelectedItem is CuentaMonedaTag t)
                {
                    acb.Tag = t;
                    alSeleccionar?.Invoke(t);
                }
            };

            // Texto sin match al salir => restaurar (mismo patrón que TxtMoneda_LostFocus)
            acb.LostFocus += (_, _) =>
            {
                RestaurarSeleccion(acb);
                if (acb.Tag is CuentaMonedaTag tag)
                    alSeleccionar?.Invoke(tag);
            };
        }

        public static void AbrirDropDown(AutoCompleteBox acb)
        {
            if (acb.IsDropDownOpen) return;
            // IsDropDownOpen=true dispara TextUpdated -> PopulateDropDown -> RefreshView()
            // con el ItemFilter actual, por lo que la lista se puebla sola.
            acb.IsDropDownOpen = true;
        }

        /// <summary>
        /// Indica si el selector tiene texto tipeado que aún no coincide con la cuenta seleccionada.
        /// </summary>
        public static bool TieneTextoPendiente(AutoCompleteBox acb)
        {
            var texto = acb.Text?.Trim();
            if (string.IsNullOrEmpty(texto)) return false;
            if (acb.SelectedItem is CuentaMonedaTag sel &&
                string.Equals(sel.NombreCuenta, texto, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return true;
        }

        private static bool Filtrar(AutoCompleteBox acb, string? search, object? item)
        {
            if (item is not CuentaMonedaTag tag) return false;
            if (string.IsNullOrWhiteSpace(search)) return true;
            // Si el texto es exactamente la cuenta ya elegida (estado al abrir con clic),
            // mostrar la lista completa en lugar de filtrar a un solo ítem.
            if (acb.Tag is CuentaMonedaTag ultima &&
                string.Equals(search, ultima.NombreCuenta, StringComparison.OrdinalIgnoreCase))
                return true;

            var tokens = search.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length <= 1)
                return tag.NombreCuenta.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase);

            return tokens.All(t => tag.NombreCuenta.Contains(t, StringComparison.OrdinalIgnoreCase));
        }

        public static void Seleccionar(AutoCompleteBox acb, CuentaMonedaTag? tag)
        {
            acb.Tag = tag;
            acb.SelectedItem = tag;          // sincroniza el Text automáticamente
            acb.Text = tag is null ? "" : tag.NombreCuenta;
            if (acb.FindDescendantOfType<TextBox>() is TextBox tb && tag is not null)
            {
                tb.CaretIndex = tb.Text?.Length ?? 0;
            }
        }

        /// <summary>
        /// Obtiene la selección confirmada o busca la mejor coincidencia que se asemeje al texto tipeado.
        /// </summary>
        public static CuentaMonedaTag? ObtenerSeleccion(AutoCompleteBox acb)
        {
            var texto = acb.Text?.Trim();
            if (string.IsNullOrEmpty(texto)) return null;

            if (acb.SelectedItem is CuentaMonedaTag t &&
                string.Equals(t.NombreCuenta, texto, StringComparison.OrdinalIgnoreCase))
            {
                return t;
            }

            return BuscarMejorCoincidencia(acb.ItemsSource as IEnumerable<CuentaMonedaTag>, texto);
        }

        /// <summary>
        /// Busca la mejor coincidencia para un texto dentro de una lista de cuentas disponibles.
        /// Aplica orden de relevancia:
        /// 1. Coincidencia exacta
        /// 2. Comienza con el texto (StartsWith)
        /// 3. Alguna palabra dentro del nombre comienza con el texto (ej. 'sant' -> 'BANCO SANTANDER')
        /// 4. Todos los tokens coinciden como prefijo de palabras (ej. 'ban san')
        /// 5. Contiene el texto completo (Contains)
        /// 6. Contiene todos los tokens del query (ej. 'caja usd' -> 'CAJA EFECTIVO USD')
        /// </summary>
        public static CuentaMonedaTag? BuscarMejorCoincidencia(IEnumerable<CuentaMonedaTag>? items, string? texto)
        {
            if (items is null || string.IsNullOrWhiteSpace(texto)) return null;
            var query = texto.Trim();
            var lista = items.ToList();
            if (lista.Count == 0) return null;

            // 1. Coincidencia exacta
            var exacto = lista.FirstOrDefault(x => string.Equals(x.NombreCuenta.Trim(), query, StringComparison.OrdinalIgnoreCase));
            if (exacto is not null) return exacto;

            // 2. Comienza con el texto (StartsWith)
            var comienzaCon = lista.FirstOrDefault(x => x.NombreCuenta.Trim().StartsWith(query, StringComparison.OrdinalIgnoreCase));
            if (comienzaCon is not null) return comienzaCon;

            // 3. Alguna palabra dentro del nombre comienza con el texto (ej. "sant" -> "BANCO SANTANDER")
            var palabraComienza = lista.FirstOrDefault(x =>
                x.NombreCuenta.Split(SeparadoresPalabras, StringSplitOptions.RemoveEmptyEntries)
                    .Any(p => p.StartsWith(query, StringComparison.OrdinalIgnoreCase)));
            if (palabraComienza is not null) return palabraComienza;

            // 4. Múltiples palabras: cada token coincide como prefijo de alguna palabra del nombre
            var tokens = query.Split(SeparadoresPalabras, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 1)
            {
                var tokensPrefijo = lista.FirstOrDefault(x =>
                {
                    var palabras = x.NombreCuenta.Split(SeparadoresPalabras, StringSplitOptions.RemoveEmptyEntries);
                    return tokens.All(t => palabras.Any(p => p.StartsWith(t, StringComparison.OrdinalIgnoreCase)));
                });
                if (tokensPrefijo is not null) return tokensPrefijo;
            }

            // 5. Contiene el texto completo (Contains)
            var contiene = lista.FirstOrDefault(x => x.NombreCuenta.Contains(query, StringComparison.OrdinalIgnoreCase));
            if (contiene is not null) return contiene;

            // 6. Contiene todos los tokens del query (ej. "caja usd" -> "CAJA EFECTIVO USD")
            if (tokens.Length > 1)
            {
                var contieneTodos = lista.FirstOrDefault(x =>
                    tokens.All(t => x.NombreCuenta.Contains(t, StringComparison.OrdinalIgnoreCase)));
                if (contieneTodos is not null) return contieneTodos;
            }

            return null;
        }

        private static void RestaurarSeleccion(AutoCompleteBox acb)
        {
            if (acb.IsDropDownOpen) return;                 // LostFocus hacia el popup propio
            var actual = ObtenerSeleccion(acb);
            if (actual is not null) { Seleccionar(acb, actual); return; }

            // Texto sin match: volver a la última válida si sigue en la lista vigente
            var items = (acb.ItemsSource as IEnumerable<CuentaMonedaTag>)?.ToList() ?? new List<CuentaMonedaTag>();
            if (acb.Tag is CuentaMonedaTag ultima && items.Contains(ultima))
                Seleccionar(acb, ultima);
            else
                Seleccionar(acb, null);
        }

        // ── Construcción de listas (compartida por Compra y Venta) ──

        /// <summary>Todas las cuentas operables (excluye la cuenta contable "Externo"),
        /// con tags que llevan la moneda indicada.</summary>
        public static List<CuentaMonedaTag> ConstruirTags(IEnumerable<CuentaDto> cuentas, string moneda) =>
            cuentas.Where(c => c.Tipo != "Externo")
                   .OrderBy(c => c.Nombre)
                   .Select(c => new CuentaMonedaTag { CuentaId = c.Id, Moneda = moneda, NombreCuenta = c.Nombre })
                   .ToList();

        /// <summary>Primera caja Tipo=="Efectivo" con saldo en la moneda (ej. "EFECTIVO USD"), o null.</summary>
        public static CuentaMonedaTag? PrimeraCajaEfectivo(
            IEnumerable<CuentaDto> cuentas, string moneda, List<CuentaMonedaTag> tags)
        {
            var caja = cuentas.Where(c => c.Tipo == "Efectivo")
                              .OrderBy(c => c.Nombre)
                              .FirstOrDefault(c => c.Saldos.Any(s => s.Moneda == moneda));
            return caja is null ? null : tags.FirstOrDefault(t => t.CuentaId == caja.Id);
        }
    }
}
