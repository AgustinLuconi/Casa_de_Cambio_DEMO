using Avalonia.Controls;
using System;

namespace SistemaCambio.Views.Helpers
{
    public static class WindowSizing
    {
        /// <summary>Limita el tamaño de la ventana al área de trabajo de la pantalla (margen = fracción máxima).</summary>
        public static void AjustarAEspacioDisponible(Window window, double margen = 0.92)
        {
            var screen = window.Screens?.Primary;
            if (screen is null) return;
            var area = screen.WorkingArea;
            var escala = screen.Scaling;
            window.MaxWidth = Math.Floor(area.Width / escala * margen);
            window.MaxHeight = Math.Floor(area.Height / escala * margen);
        }
    }
}
