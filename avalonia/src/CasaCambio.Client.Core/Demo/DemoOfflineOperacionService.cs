using CasaCambio.Shared.Requests;
using SistemaCambio.ApiClient;
using SistemaCambio.Services.Offline;

namespace SistemaCambio.Demo;

/// <summary>
/// En la demo siempre hay "conexión": las operaciones se envían directo al servicio en memoria,
/// sin cola local de pendientes (la app real guarda en SQLite cuando no hay red).
/// </summary>
public sealed class DemoOfflineOperacionService : IOfflineOperacionService
{
    private readonly ICasaCambioApiClient _api;
    public event Action<string>? OnOperacionGuardadaOffline { add { } remove { } }

    public DemoOfflineOperacionService(ICasaCambioApiClient api) => _api = api;

    public async Task<OfflineOperacionResult> GuardarCompraAsync(CrearOperacionRequest request)
    {
        var r = await _api.CrearCompraAsync(request);
        return new OfflineOperacionResult { Exitoso = r.Exitoso, Mensaje = r.Mensaje, OperacionId = r.OperacionId };
    }

    public async Task<OfflineOperacionResult> GuardarVentaAsync(CrearOperacionRequest request)
    {
        var r = await _api.CrearVentaAsync(request);
        return new OfflineOperacionResult { Exitoso = r.Exitoso, Mensaje = r.Mensaje, OperacionId = r.OperacionId };
    }

    public async Task<OfflineOperacionResult> GuardarCreditoDebitoAsync(CrearCreditoDebitoRequest request)
    {
        var r = await _api.CrearCreditoDebitoAsync(request);
        return new OfflineOperacionResult { Exitoso = r.Exitoso, Mensaje = r.Mensaje, OperacionId = r.OperacionId };
    }

    public async Task<OfflineArbitrajeResult> GuardarArbitrajeAsync(CrearArbitrajeRequest request)
    {
        var r = await _api.CrearArbitrajeAsync(request);
        return new OfflineArbitrajeResult
        {
            Exitoso = r.Exitoso, Mensaje = r.Mensaje, OperacionIdCompra = r.OperacionIdCompra, OperacionIdVenta = r.OperacionIdVenta
        };
    }

    public Task<int> ObtenerPendientesCountAsync() => Task.FromResult(0);
}
