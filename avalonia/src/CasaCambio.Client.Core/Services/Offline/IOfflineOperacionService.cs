using CasaCambio.Shared.Requests;

namespace SistemaCambio.Services.Offline;

public interface IOfflineOperacionService
{
    Task<OfflineOperacionResult> GuardarCompraAsync(CrearOperacionRequest request);
    Task<OfflineOperacionResult> GuardarVentaAsync(CrearOperacionRequest request);
    Task<OfflineOperacionResult> GuardarCreditoDebitoAsync(CrearCreditoDebitoRequest request);
    Task<OfflineArbitrajeResult> GuardarArbitrajeAsync(CrearArbitrajeRequest request);
    Task<int> ObtenerPendientesCountAsync();
    event Action<string>? OnOperacionGuardadaOffline;
}

public class OfflineOperacionResult
{
    public bool Exitoso { get; set; }
    public string Mensaje { get; set; } = "";
    public int? OperacionId { get; set; }
    public string? LocalId { get; set; }
    public bool IsOffline { get; set; }
}

public class OfflineArbitrajeResult
{
    public bool Exitoso { get; set; }
    public string Mensaje { get; set; } = "";
    public int? OperacionIdCompra { get; set; }
    public int? OperacionIdVenta { get; set; }
    public string? LocalId { get; set; }
    public bool IsOffline { get; set; }
}
