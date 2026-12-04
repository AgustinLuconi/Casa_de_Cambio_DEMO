using Microsoft.Extensions.DependencyInjection;
using SistemaCambio.ApiClient;
using SistemaCambio.Demo;
using SistemaCambio.Services.Offline;

namespace SistemaCambio.Services
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registra los servicios de la demo: mismas interfaces que la app real, pero con
        /// implementaciones en memoria (sin HTTP, sin SQLite, sin sincronización).
        /// </summary>
        public static IServiceCollection ConfigurarServicios(this IServiceCollection services)
        {
            services.AddSingleton<AuthTokenStore>();
            services.AddSingleton<DemoStore>();
            services.AddSingleton<ICasaCambioApiClient, FakeCasaCambioApiClient>();
            services.AddSingleton<IConnectivityChecker, DemoConnectivityChecker>();
            services.AddSingleton<IOfflineOperacionService, DemoOfflineOperacionService>();
            return services;
        }
    }
}
