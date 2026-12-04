namespace SistemaCambio.Services
{
    /// <summary>Escape de campos CSV (RFC 4180) con neutralización de inyección de fórmulas en Excel/Calc.</summary>
    public static class CsvHelper
    {
        public static string Campo(string? valor)
        {
            var v = valor ?? "";
            if (v.Length > 0 && "=+-@\t\r".IndexOf(v[0]) >= 0) v = "'" + v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
    }
}
