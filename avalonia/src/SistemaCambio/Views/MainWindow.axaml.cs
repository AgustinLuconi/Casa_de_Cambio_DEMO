using SistemaCambio.Hosting;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using SistemaCambio.ApiClient;
using SistemaCambio.Models;
using SistemaCambio.Services;
using SistemaCambio.ViewModels;
using SistemaCambio.Views.Controls;
using SistemaCambio.Views.Helpers;
using CasaCambio.Shared.DTOs;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SistemaCambio.Views;

public partial class MainWindow : DemoWindow
{
    private MainWindowViewModel? _viewModel;
    private bool _historialVisible;
    private int _notificacionesNoVistas;

    public MainWindow()
    {
        InitializeComponent();
        WindowSizing.AjustarAEspacioDisponible(this);
        Services.NotificationService.Initialize(notificationPanel);
        Services.NotificationService.HistorialActualizado += ActualizarBadgeHistorial;
        AddHandler(PointerPressedEvent, VentanaPointerPressed, handledEventsToo: false);

        MostrarVersionEnFooter();

        DataContextChanged += (s, e) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                _viewModel = vm;
                _viewModel.SolicitarAbrirVentana += AbrirVentanaPorNombre;
                _viewModel.SolicitarDetalleCuenta += async (id) => await AbrirDetalleCuentaWindow(id);
                _viewModel.SolicitarEdicionCuenta += async (id) => await AbrirEdicionCuentaWindow(id);
                _viewModel.MostrarMensajeEvent += MostrarMensajeEnUI;
                _viewModel.MostrarConfirmacionEvent += (t, m) => DialogHelper.ConfirmarAsync(this, t, m, "Si, eliminar cuenta", destructivo: true);

                // Vista agrupada de Cuentas para la grilla (Efectivo / Cliente / Generales) —
                // vive acá y no en el ViewModel porque DataGridCollectionView es un tipo de
                // Avalonia.Controls.DataGrid (los ViewModels no referencian tipos de UI).
                // Envuelve la misma colección: Clear()/Add() sobre vm.Cuentas la actualiza sola.
                var cuentasAgrupadas = new DataGridCollectionView(vm.Cuentas);
                cuentasAgrupadas.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(CuentaGrupoItem.GrupoNombre)));
                dgCuentas.ItemsSource = cuentasAgrupadas;

                // La agrupación del DataGrid no se actualiza sola cuando la colección se llena en bloque
                // (Clear + Add): se reconstruye la vista agrupada tras cada refresco.
                var pendiente = false;
                vm.Cuentas.CollectionChanged += (_, _) =>
                {
                    if (pendiente) return;
                    pendiente = true;
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        pendiente = false;
                        var v = new DataGridCollectionView(vm.Cuentas);
                        v.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(CuentaGrupoItem.GrupoNombre)));
                        dgCuentas.ItemsSource = v;
                    });
                };
            }
        };
    }

    private async void AbrirVentanaPorNombre(string nombreVentana)
    {
        switch (nombreVentana)
        {
            case "Arbitraje": await AbrirArbitrajeWindow(); break;
            case "Cuentas": BtnCuentas_Click(null, null); break;
            case "Compra": await AbrirCompraWindow(); break;
            case "Venta": await AbrirVentaWindow(); break;
            case "CreditoDebito": await AbrirCreditoDebitoWindow(); break;
            case "Arqueo": await AbrirArqueoWindow(); break;
            case "Movimientos": await AbrirMovimientosWindow(); break;
            case "NuevaCuenta": await AbrirNuevaCuentaWindow(); break;
            case "Reportes": await AbrirReportesWindow(); break;
            case "Configuracion": await AbrirConfiguracionWindow(); break;
        }
    }

    private void BtnCuentas_Click(object? sender, RoutedEventArgs e)
    {
        cuentasPanel.IsVisible = true;
        dgCuentas.IsVisible = true;
        txtMainTitle.Text = "Cuentas Overview";
        btnCuentas.Classes.Set("SidebarButtonActive", true);
        btnCuentas.Classes.Set("SidebarButton", false);
        _viewModel?.RefrescarDatos();
    }

    private void MostrarVersionEnFooter()
    {
        txtVersion.Text = "Sistema v1.6.4 · DEMO";
    }

    private async void BtnCompra_Click(object? sender, RoutedEventArgs e) => await AbrirCompraWindow();
    private async void BtnVenta_Click(object? sender, RoutedEventArgs e) => await AbrirVentaWindow();
    private async void BtnArbitraje_Click(object? sender, RoutedEventArgs e) => await AbrirArbitrajeWindow();
    private async void BtnCreditoDebito_Click(object? sender, RoutedEventArgs e) => await AbrirCreditoDebitoWindow();
    private async void BtnArqueo_Click(object? sender, RoutedEventArgs e) => await AbrirArqueoWindow();
    private async void BtnMovimientos_Click(object? sender, RoutedEventArgs e) => await AbrirMovimientosWindow();

    private async void BtnCierreCaja_Click(object? sender, RoutedEventArgs e)
    {
        var cierreWindow = new CierreCajaWindow();
        await cierreWindow.ShowDialog(this);
        _viewModel?.RefrescarDatos();
        _viewModel?.VerificarDiaCerradoAsync();
    }

    private async void BtnMiCuenta_Click(object? sender, RoutedEventArgs e)
    {
        var w = new MiCuentaWindow();
        await w.ShowDialog(this);
        if (w.CerroSesion)
            await RegresarALoginAsync();
    }

    private Task RegresarALoginAsync()
    {
        App.MostrarLogin();
        return Task.CompletedTask;
    }

    private async void BtnReportes_Click(object? sender, RoutedEventArgs e) => await AbrirReportesWindow();
    private async void BtnPosicionDiaria_Click(object? sender, RoutedEventArgs e) => await AbrirPosicionDiariaWindow();
    private async void BtnConfiguracion_Click(object? sender, RoutedEventArgs e) => await AbrirConfiguracionWindow();
    private async void BtnNuevaCuenta_Click(object? sender, RoutedEventArgs e) => await AbrirNuevaCuentaWindow();

    private async Task AbrirNuevaCuentaWindow() { var w = new NuevaCuentaWindow(); await w.ShowDialog(this); _viewModel?.RefrescarDatos(); }
    private async Task AbrirEdicionCuentaWindow(int cuentaId) { var w = new NuevaCuentaWindow(cuentaId); await w.ShowDialog(this); _viewModel?.RefrescarDatos(); }
    private async Task AbrirDetalleCuentaWindow(int cuentaId) { var w = new DetalleCuentaWindow(cuentaId); await w.ShowDialog(this); }

    private void MostrarMensajeEnUI(string titulo, string mensaje)
    {
        if (titulo == "Error") Services.NotificationService.Error(titulo, mensaje);
        else Services.NotificationService.Success(titulo, mensaje);
    }

    private async void BtnExportar_Click(object? sender, RoutedEventArgs e)
    {
        var csv = _viewModel?.GenerarCsvCuentas();
        if (csv == null) return;
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "Exportar Cuentas", SuggestedFileName = $"cuentas_{DateTime.Now:yyyyMMdd}.csv", FileTypeChoices = new[] { new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } } } });
        if (file != null)
        {
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(csv);
        }
    }

    private async Task AbrirCompraWindow()
    {
        if (_viewModel?.DiaCerrado ?? false) { Services.NotificationService.Warning("Día cerrado", "No se pueden registrar operaciones."); return; }
        var w = new CompraWindow(); await w.ShowDialog(this); _viewModel?.RefrescarDatos();
    }
    private async Task AbrirVentaWindow()
    {
        if (_viewModel?.DiaCerrado ?? false) { Services.NotificationService.Warning("Día cerrado", "No se pueden registrar operaciones."); return; }
        var w = new VentaWindow(); await w.ShowDialog(this); _viewModel?.RefrescarDatos();
    }
    private async Task AbrirCreditoDebitoWindow()
    {
        if (_viewModel?.DiaCerrado ?? false) { Services.NotificationService.Warning("Día cerrado", "No se pueden registrar operaciones."); return; }
        var w = new CreditoDebitoWindow(); await w.ShowDialog(this); _viewModel?.RefrescarDatos();
    }
    private async Task AbrirArbitrajeWindow()
    {
        if (_viewModel?.DiaCerrado ?? false) { Services.NotificationService.Warning("Día cerrado", "No se pueden registrar operaciones."); return; }
        var w = new ArbitrajeWindow(); await w.ShowDialog(this); _viewModel?.RefrescarDatos();
    }
    private async Task AbrirArqueoWindow() { var w = new ArqueoWindow(); await w.ShowDialog(this); _viewModel?.RefrescarDatos(); }
    private async Task AbrirMovimientosWindow() { var w = new DetalleMovimientosWindow(); await w.ShowDialog(this); }
    private async Task AbrirReportesWindow() { var w = new ReportesWindow(); await w.ShowDialog(this); }
    private async Task AbrirPosicionDiariaWindow() { var w = new PosicionDiariaWindow(); await w.ShowDialog(this); }
    private async Task AbrirConfiguracionWindow() { var w = new ConfiguracionWindow(); await w.ShowDialog(this); }

    // ── Historial de notificaciones ──────────────────────────────────────────

    public void RestaurarNotificationPanel()
    {
        Services.NotificationService.Initialize(notificationPanel);
    }

    private void BtnHistorial_Click(object? sender, RoutedEventArgs e)
    {
        _historialVisible = !_historialVisible;
        panelHistorial.IsVisible = _historialVisible;

        if (_historialVisible)
        {
            _notificacionesNoVistas = 0;
            ActualizarBadgeHistorial();
            ActualizarListaHistorial();
        }
    }

    private void BtnLimpiarHistorial_Click(object? sender, RoutedEventArgs e)
    {
        Services.NotificationService.LimpiarHistorial();
        ActualizarListaHistorial();
    }

    private void ActualizarBadgeHistorial()
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (!_historialVisible)
                _notificacionesNoVistas++;

            var count = _notificacionesNoVistas;
            badgeHistorial.IsVisible = count > 0;
            txtBadgeCount.Text = count > 9 ? "9+" : count.ToString();
        });
    }

    private void ActualizarListaHistorial()
    {
        var items = Services.NotificationService.Historial
            .Select(n => new HistorialNotificacionItem
            {
                Title     = n.Title,
                Message   = n.Message,
                Timestamp = n.Timestamp,
                Type      = n.Type
            }).ToList();

        icHistorial.ItemsSource = items;
        txtSinNotificaciones.IsVisible = items.Count == 0;
    }

    private void VentanaPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_historialVisible) return;

        var pos = e.GetPosition(panelHistorial);
        var bounds = panelHistorial.Bounds;
        bool dentroPanel = pos.X >= 0 && pos.Y >= 0 && pos.X <= bounds.Width && pos.Y <= bounds.Height;

        if (!dentroPanel)
        {
            _historialVisible = false;
            panelHistorial.IsVisible = false;
        }
    }
}
