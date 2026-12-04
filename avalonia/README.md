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
└─ SistemaCambio.Desktop/      # Punto de entrada de escritorio (Avalonia.Desktop)
```

Los ViewModels y las vistas hablan con `ICasaCambioApiClient`; en la app real esa interfaz se implementa contra un servidor, y aquí contra `FakeCasaCambioApiClient`, que aplica las mismas reglas contables (partida doble, PPP, límites de deuda, cajas sin saldo negativo, anulación por contra-asiento, cierre diario).

## Diferencias con la app real

- Los servicios se reemplazan por implementaciones en memoria con datos ficticios (`Client.Core/Demo`).
- Sin actualizaciones automáticas, base local SQLite ni sincronización offline.
- La exportación a PDF no está incluida (la de CSV sí).

## Compilar y ejecutar (opcional)

Requiere .NET 8 SDK:

```bash
dotnet run --project src/SistemaCambio.Desktop
```

El login viene precargado (usuario `demo`, contraseña `demo1234`).
