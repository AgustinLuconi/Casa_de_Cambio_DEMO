using SistemaCambio.Hosting;

namespace SistemaCambio.Views.Helpers
{
    public static class WindowSizing
    {
        // En el navegador no hay pantallas múltiples ni área de trabajo del sistema operativo:
        // WindowHost ya limita cada panel modal al área visible del navegador. Se conserva el
        // método para no tocar las ventanas que lo invocan.
        public static void AjustarAEspacioDisponible(DemoWindow window, double margen = 0.92)
        {
        }
    }
}
