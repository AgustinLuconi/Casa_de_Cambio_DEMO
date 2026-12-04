using System.Globalization;
using System.Linq;

namespace SistemaCambio.Services
{
    public static class MontoHelper
    {
        /// <summary>
        /// Parsea un monto en formato argentino (10.000.000,00) o americano (10,000,000.00)
        /// </summary>
        public static decimal Parsear(string? texto)
        {
            TryParsear(texto, out decimal resultado);
            return resultado;
        }

        /// <summary>
        /// Igual que <see cref="Parsear"/>, pero permite distinguir un texto inválido (devuelve
        /// false) de un 0 real tipeado a propósito (devuelve true con resultado 0).
        /// </summary>
        public static bool TryParsear(string? texto, out decimal resultado)
        {
            resultado = 0;
            if (string.IsNullOrWhiteSpace(texto)) return false;

            // Limpiar espacios
            string limpio = texto.Trim();

            // Detectar formato: si tiene punto como separador de miles y coma como decimal
            // Formato argentino: 1.234.567,89
            // Formato americano: 1,234,567.89

            // Contar puntos y comas
            int puntos = limpio.Count(c => c == '.');
            int comas = limpio.Count(c => c == ',');

            // Si hay múltiples puntos, son separadores de miles (formato argentino)
            if (puntos > 1 || (puntos == 1 && comas == 1 && limpio.IndexOf('.') < limpio.IndexOf(',')))
            {
                // Formato argentino: 1.234.567,89 → quitar puntos, cambiar coma por punto
                limpio = limpio.Replace(".", "").Replace(",", ".");
            }
            // Si hay múltiples comas, son separadores de miles (formato americano)
            else if (comas > 1 || (comas == 1 && puntos == 1 && limpio.IndexOf(',') < limpio.IndexOf('.')))
            {
                // Formato americano: 1,234,567.89 → quitar comas
                limpio = limpio.Replace(",", "");
            }
            // Si solo hay una coma y ningún punto, la coma es decimal
            else if (comas == 1 && puntos == 0)
            {
                limpio = limpio.Replace(",", ".");
            }
            // Si solo hay un punto y ninguna coma:
            // Si tiene exactamente 3 dígitos luego del punto (ej: 1.000 o 180.000), es separador de miles argentino.
            // Si tiene otra cantidad de dígitos (ej: 100.5, 100.25, 1.2345), se asume punto decimal.
            else if (puntos == 1 && comas == 0)
            {
                int idx = limpio.IndexOf('.');
                int digitosDespues = limpio.Length - idx - 1;
                if (digitosDespues == 3)
                {
                    limpio = limpio.Replace(".", "");
                }
            }

            return decimal.TryParse(limpio, NumberStyles.Any, CultureInfo.InvariantCulture, out resultado);
        }

        /// <summary>
        /// Formatea un decimal para mostrar en formato argentino.
        /// Si el valor no tiene decimales (número entero), no muestra decimales.
        /// Si tiene decimales, respeta hasta maxDecimales sin ceros redundantes al final (o 2 si maxDecimales == 2).
        /// </summary>
        public static string Formatear(decimal valor, int maxDecimales = 2)
        {
            var culture = new CultureInfo("es-AR");
            if (maxDecimales <= 0 || valor % 1 == 0)
                return valor.ToString("N0", culture);

            if (maxDecimales == 2)
                return valor.ToString("N2", culture);

            string format = "#,##0." + new string('#', maxDecimales);
            return valor.ToString(format, culture);
        }
    }
}
