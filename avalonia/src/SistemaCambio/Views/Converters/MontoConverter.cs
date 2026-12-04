using System;
using System.Globalization;
using Avalonia.Data.Converters;
using SistemaCambio.Services;

namespace SistemaCambio.Views.Converters
{
    // Formatea/parsea decimal <-> texto usando MontoHelper en vez de la conversión implícita
    // de Avalonia (que usa CultureInfo.CurrentCulture del sistema operativo, no siempre la
    // misma que el formato argentino que el resto de la app asume). Evita que un monto
    // tipeado con separador de miles se pierda silenciosamente al no poder parsearse.
    public class MontoConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is decimal d ? MontoHelper.Formatear(d) : value;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is string s ? MontoHelper.Parsear(s) : 0m;
    }
}
