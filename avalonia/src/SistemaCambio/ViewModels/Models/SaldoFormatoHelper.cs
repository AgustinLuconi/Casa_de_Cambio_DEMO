namespace SistemaCambio.ViewModels.Models
{
    // Un saldo negativo es siempre una situación de deuda inequívoca (nadie puede tener menos
    // que cero sin que algo/alguien esté en descubierto), así que se resalta en rojo en
    // cualquier vista. Un saldo positivo, en cambio, no significa necesariamente "me deben" —
    // la mayoría de las veces es simplemente la plata que hay en una caja, algo completamente
    // normal — así que se muestra neutral, sin remarcarlo como si fuera un crédito. Mismo color
    // que DangerBrush/SecondaryTextBrush en App.axaml, para que la señal sea consistente en toda
    // la app aunque estos controles no puedan usar DynamicResource (el binding viaja como string).
    public static class SaldoFormatoHelper
    {
        public const string ColorDeuda = "#DC2626";
        public const string ColorNeutro = "#64748B";

        public static string Formatear(decimal saldo) => saldo.ToString("N2");

        public static string ColorPorSigno(decimal saldo) => saldo < 0 ? ColorDeuda : ColorNeutro;
    }
}
