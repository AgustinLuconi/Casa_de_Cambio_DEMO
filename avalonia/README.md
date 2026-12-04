# Treasury ERP — Código de referencia (Avalonia / .NET)

Esta carpeta muestra **cómo está construida la aplicación real**: C# · .NET 8 · Avalonia · MVVM (CommunityToolkit.Mvvm), vistas en XAML, inyección de dependencias y una capa de servicios detrás de interfaces.

> La demo que se puede probar en el navegador es la versión HTML/CSS/JS de la raíz del repositorio. Esta carpeta es sólo **código de referencia**: no se publica ni hace falta ejecutarla. Todo usa datos ficticios y servicios en memoria; no hay servidor, base de datos ni credenciales.

## Estructura

```
src/
├─ CasaCambio.Shared/          # DTOs, requests y responses (contratos compartidos)
├─ CasaCambio.Client.Core/     # Interfaces de servicios + implementaciones de la demo
│  ├─ ApiClient/               #   ICasaCambioApiClient, AuthTokenStore
│  ├─ Services/Offline/        #   IOfflineOperacionService, IConnectivityChecker
│  └─ Demo/                    #   DemoStore (reglas contables en memoria), FakeCasaCambioApiClient, ...
├─ SistemaCambio/              # UI: Views (XAML) + ViewModels (CommunityToolkit.Mvvm) + Models + Services
│  └─ Hosting/                 #   DemoWindow / WindowHost: ventanas modales dentro del canvas del navegador
└─ SistemaCambio.Browser/      # Head WebAssembly (Avalonia.Browser)
```

Los ViewModels y las vistas hablan con `ICasaCambioApiClient`; en la app real esa interfaz se implementa contra un servidor, y aquí contra `FakeCasaCambioApiClient`, que aplica las mismas reglas contables (partida doble, PPP, límites de deuda, cajas sin saldo negativo, anulación por contra-asiento, cierre diario).

## Diferencias con la app de escritorio

- Las ventanas nativas se reemplazan por paneles modales (`Hosting/DemoWindow`).
- Sin actualizaciones automáticas, base local SQLite ni sincronización offline.
- La exportación a PDF no está disponible (la de CSV sí).

## Compilar y ejecutar (opcional)

Requiere .NET 8 SDK y el workload `wasm-tools`:

```bash
dotnet workload install wasm-tools
dotnet publish src/SistemaCambio.Browser -c Release -o out
cd out/wwwroot && python3 -m http.server 8080   # abrir http://localhost:8080
```

La primera carga descarga el runtime de .NET (~14 MB comprimido); luego queda en caché del navegador.
