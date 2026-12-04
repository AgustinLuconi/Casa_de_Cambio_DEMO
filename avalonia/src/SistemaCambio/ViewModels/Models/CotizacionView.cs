using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SistemaCambio.ViewModels.Models
{
    public partial class CotizacionView : ObservableObject
    {
        public string MonedaCodigo { get; set; } = "";
        public DateTime Fecha { get; set; }

        [ObservableProperty] private decimal _cotizacionCompra;
        [ObservableProperty] private decimal _cotizacionVenta;
    }
}
