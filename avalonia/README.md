# Treasury ERP — Demo Avalonia (WebAssembly)

Versión de la demo que conserva la **arquitectura real** de la aplicación de escritorio (C# · .NET 8 · Avalonia · MVVM) y corre 100 % en el navegador gracias a WebAssembly.

> Todo vive en la memoria del navegador: no hay servidor, base de datos ni credenciales. Los datos son ficticios y se reinician al recargar o al cerrar sesión. Para entrar sirve cualquier usuario y contraseña.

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

Los ViewModels y las vistas hablan con `ICasaCambioApiClient`; en la app de escritorio esa interfaz se implementa contra un servidor, y aquí contra `FakeCasaCambioApiClient`, que aplica las mismas reglas contables (partida doble, PPP, límites de deuda, cajas sin saldo negativo, anulación por contra-asiento, cierre diario).

## Diferencias con la app de escritorio

- Las ventanas nativas se reemplazan por paneles modales (`Hosting/DemoWindow`).
- Sin actualizaciones automáticas, base local SQLite ni sincronización offline.
- La exportación a PDF no está disponible (la de CSV sí).

## Compilar y ejecutar

Requiere .NET 8 SDK y el workload `wasm-tools`:

```bash
dotnet workload install wasm-tools
dotnet publish src/SistemaCambio.Browser -c Release -o out
cd out/wwwroot && python3 -m http.server 8080   # abrir http://localhost:8080
```

La primera carga descarga el runtime de .NET (~14 MB comprimido); luego queda en caché del navegador.
