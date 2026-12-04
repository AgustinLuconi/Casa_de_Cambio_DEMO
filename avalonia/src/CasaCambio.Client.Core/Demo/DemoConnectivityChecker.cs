using SistemaCambio.Services.Offline;

namespace SistemaCambio.Demo;

/// <summary>Conectividad simulada: la demo siempre está "en línea".</summary>
public sealed class DemoConnectivityChecker : IConnectivityChecker
{
    public bool IsOnline => true;
    public Task<bool> CheckAsync() => Task.FromResult(true);
    public event Action<bool>? OnConnectivityChanged { add { } remove { } }
}
