param([string]$Destino = 'artifacts/entrega-final', [switch]$ValidarSqlServer)
$ErrorActionPreference = 'Stop'
$raizProyecto = Split-Path $PSScriptRoot -Parent
Push-Location $raizProyecto
$entornoAnterior = $env:ASPNETCORE_ENVIRONMENT
try {
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    function Ejecutar-Dotnet {
        & dotnet @args
        if ($LASTEXITCODE -ne 0) { throw "Falló dotnet ($LASTEXITCODE). No se completó el paquete." }
    }
    $salidaEntrega = [IO.Path]::GetFullPath($Destino, $raizProyecto)
    New-Item -ItemType Directory -Path $salidaEntrega -Force | Out-Null
    $publicacionTemporal = Join-Path ([IO.Path]::GetTempPath()) ('AlmaFloral-publicacion-' + [Guid]::NewGuid().ToString('N'))
    Ejecutar-Dotnet test tests/AlmaFloral.Web.Tests/AlmaFloral.Web.Tests.csproj --configuration Release --logger 'trx;LogFileName=pruebas.trx' --results-directory (Join-Path $salidaEntrega 'resultados')
    Ejecutar-Dotnet tool restore
    Ejecutar-Dotnet ef migrations has-pending-model-changes --project src/AlmaFloral.Web/AlmaFloral.Web.csproj --configuration Release --no-build
    Ejecutar-Dotnet ef migrations script 20261121014654_AgregarAdministracionYPostventa 20261130133230_EntregaFinalCarritoHistorialFotografias --idempotent --project src/AlmaFloral.Web/AlmaFloral.Web.csproj --configuration Release --no-build --output (Join-Path $salidaEntrega 'actualizar-entrega-final.sql')
    if ($ValidarSqlServer) {
        & dotnet run --project tests/AlmaFloral.Simulaciones.SqlServer/AlmaFloral.Simulaciones.SqlServer.csproj --configuration Release -- --script (Join-Path $salidaEntrega 'actualizar-entrega-final.sql') 2>&1 | Tee-Object -FilePath (Join-Path $salidaEntrega 'resultados/sqlserver.log')
        if ($LASTEXITCODE -ne 0) { throw 'Falló la simulación SQL Server. No se preparó el paquete.' }
    }
    Ejecutar-Dotnet publish src/AlmaFloral.Web/AlmaFloral.Web.csproj --configuration Release '-p:UseAppHost=false' --output $publicacionTemporal
    Compress-Archive -Path (Join-Path $publicacionTemporal '*') -DestinationPath (Join-Path $salidaEntrega 'alma-floral-web.zip') -Force
    Copy-Item -LiteralPath (Join-Path $raizProyecto 'documentacion/entrega-final/GUIA.md') -Destination $salidaEntrega
    Write-Host "Paquete preparado en $salidaEntrega"
    if (!$ValidarSqlServer) { Write-Host 'Simulación SQL Server omitida. Añadir -ValidarSqlServer para comprobarla antes de publicar.' }
    Write-Host 'El servidor publicado permanece intacto.'
} finally {
    $env:ASPNETCORE_ENVIRONMENT = $entornoAnterior
    Pop-Location
}
