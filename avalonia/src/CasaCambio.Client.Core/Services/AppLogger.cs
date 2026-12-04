using System;
using System.Diagnostics;

namespace SistemaCambio.Services
{
    /// <summary>Logger mínimo: en el navegador no hay sistema de archivos, así que sólo escribe en la consola de depuración.</summary>
    public static class AppLogger
    {
        public static void Warn(string source, Exception ex) =>
            Warn(source, $"{ex.GetType().Name}: {ex.Message}");

        public static void Warn(string source, string message) =>
            Debug.WriteLine($"[{DateTime.Now:HH:mm:ss}] WARN [{source}] {message}");
    }
}
