using SistemaCambio.Hosting;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Material.Icons;
using Microsoft.Extensions.DependencyInjection;
using SistemaCambio.ApiClient;
using SistemaCambio.Services;
using SistemaCambio.ViewModels;
using SistemaCambio.ViewModels.Models;
using SistemaCambio.Views.Helpers;
using CasaCambio.Shared.DTOs;
using System;

namespace SistemaCambio.Views
{
    public partial class ConfiguracionWindow : DemoWindow
    {
        private readonly ConfiguracionViewModel _viewModel;

        public ConfiguracionWindow()
        {
            InitializeComponent();
            WindowSizing.AjustarAEspacioDisponible(this);
            NotificationService.Initialize(notificationPanel);
            Closed += (_, _) => (Owner as MainWindow)?.RestaurarNotificationPanel();
            dpFechaCotizacion.SelectedDate = new DateTimeOffset(DateTime.Today);

            var apiClient = App.Services.GetRequiredService<ICasaCambioApiClient>();
            var dialogService = new WindowDialogService(this);
            _viewModel = new ConfiguracionViewModel(apiClient, dialogService);
            DataContext = _viewModel;

            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            if (version != null)
                txtVersionSistema.Text = $"{version.Major}.{version.Minor}.{version.Build}";
        }

        private bool _isDarkMode = true;

        private void ToggleTema_Click(object? sender, PointerPressedEventArgs e)
        {
            _isDarkMode = !_isDarkMode;
            if (Application.Current != null)
                Application.Current.RequestedThemeVariant = _isDarkMode ? ThemeVariant.Dark : ThemeVariant.Light;

            if (_isDarkMode)
            {
                toggleTemaKnob.HorizontalAlignment = HorizontalAlignment.Left;
                toggleTemaKnob.Margin = new Thickness(3, 0, 0, 0);
                iconTema.Kind = MaterialIconKind.WeatherNight;
                iconTema.Foreground = Avalonia.Media.Brush.Parse("#1a6fa8");
            }
            else
            {
                toggleTemaKnob.HorizontalAlignment = HorizontalAlignment.Right;
                toggleTemaKnob.Margin = new Thickness(0, 0, 3, 0);
                iconTema.Kind = MaterialIconKind.WeatherSunny;
                iconTema.Foreground = Avalonia.Media.Brush.Parse("#d97706");
            }
        }

        private async void BtnEliminarMoneda_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is MonedaDto moneda)
                await _viewModel.EliminarMonedaAsync(moneda);
        }

        private void BtnCerrar_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();

        public void TextBox_GotFocus(object? sender, GotFocusEventArgs e)
        {
            if (sender is not TextBox tb) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (MontoHelper.Parsear(tb.Text) == 0)
                    tb.Clear();
                else
                    tb.SelectAll();
            });
        }

        public void TextBox_LostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (sender is TextBox tb && string.IsNullOrWhiteSpace(tb.Text))
                tb.Text = "0";
        }

        private async void DgCotizaciones_CellEditEnded(object? sender, DataGridCellEditEndedEventArgs e)
        {
            if (e.EditAction != DataGridEditAction.Commit) return;
            if (e.Row.DataContext is CotizacionView item)
                await _viewModel.GuardarEdicionCotizacionAsync(item);
        }
    }
}
