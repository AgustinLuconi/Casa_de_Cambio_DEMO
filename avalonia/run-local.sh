#!/usr/bin/env bash
# Compila la demo Avalonia (WebAssembly) y la sirve en http://localhost:8080
set -e
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1
cd "$(dirname "$0")"
dotnet publish src/SistemaCambio.Browser -c Release -o out
echo "Abrí http://localhost:8080  (Ctrl+C para detener)"
cd out/wwwroot && python3 -m http.server 8080
