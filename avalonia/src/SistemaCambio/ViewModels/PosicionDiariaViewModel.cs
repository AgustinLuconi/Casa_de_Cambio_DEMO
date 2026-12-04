using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SistemaCambio.ApiClient;
using SistemaCambio.Services;

namespace SistemaCambio.ViewModels
{
    public partial class PosicionDiariaViewModel : ViewModelBase
    {
        private readonly ICasaCambioApiClient _apiClient;

        [ObservableProperty] private DateTimeOffset? _fechaDesde = new DateTimeOffset(DateTime.Today);
        [ObservableProperty] private DateTimeOffset? _fechaHasta = new DateTimeOffset(DateTime.Today);
        [ObservableProperty] private bool _sinDatos;
        [ObservableProperty] private decimal _totalGanancia;
        [ObservableProperty] private string _totalGananciaFormatted = "0,00";

        public ObservableCollection<PosicionDiariaItem> Items { get; } = new();

        public ICommand BuscarCommand { get; }

        public PosicionDiariaViewModel(ICasaCambioApiClient apiClient)
        {
            _apiClient = apiClient;
            BuscarCommand = new AsyncRelayCommand(BuscarAsync);
            Items.CollectionChanged += Items_CollectionChanged;
            _ = BuscarAsync();
        }

        private void Items_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (PosicionDiariaItem item in e.OldItems)
                    item.PropertyChanged -= Item_PropertyChanged;
            }
            if (e.NewItems != null)
            {
                foreach (PosicionDiariaItem item in e.NewItems)
                    item.PropertyChanged += Item_PropertyChanged;
            }
            RecalcularTotal();
        }

        private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PosicionDiariaItem.Ganancia))
            {
                RecalcularTotal();
            }
        }

        public void RecalcularTotal()
        {
            TotalGanancia = Items.Sum(i => i.Ganancia);
            TotalGananciaFormatted = TotalGanancia.ToString("N2", new CultureInfo("es-AR"));
        }

        private async Task BuscarAsync()
        {
            // Las fechas viajan como UTC.
            var desde = DateTime.SpecifyKind(FechaDesde?.DateTime ?? DateTime.Today, DateTimeKind.Utc);
            var hasta = DateTime.SpecifyKind(FechaHasta?.DateTime ?? DateTime.Today, DateTimeKind.Utc);
            if (hasta.Date < desde.Date)
            {
                NotificationService.Warning("Rango inválido", "La fecha 'Hasta' no puede ser anterior a 'Desde'.");
                return;
            }

            try
            {
                var posiciones = await _apiClient.ObtenerPosicionDiariaAsync(desde, hasta);
                foreach (var item in Items)
                {
                    item.PropertyChanged -= Item_PropertyChanged;
                }
                Items.Clear();
                foreach (var p in posiciones)
                {
                    Items.Add(new PosicionDiariaItem
                    {
                        Codigo = p.Codigo,
                        Nombre = p.Nombre,
                        TipoPase = p.TipoPase,
                        CapInicial = p.CapInicial,
                        CapFinal = p.CapFinal
                    });
                }
                SinDatos = Items.Count == 0;
            }
            catch (Exception ex) { NotificationService.Error("Error", ex.Message); }
        }
    }
}
