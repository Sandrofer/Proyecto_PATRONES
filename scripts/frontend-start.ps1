# Computadora FRONTEND: apunta la aplicación Blazor a la API de la computadora backend
# y la sirve en el puerto 5200. Abra http://localhost:5200 en el navegador de esta computadora.
param(
    [Parameter(Mandatory)] [string] $ApiUrl,   # p. ej. http://192.168.1.20:5100
    [int] $Port = 5200
)
$ErrorActionPreference = 'Continue'
$root = Split-Path $PSScriptRoot -Parent
$web = Join-Path $root 'frontend\src\Pos.Frontend.Web'

$ApiUrl = $ApiUrl.TrimEnd('/')
try {
    $health = Invoke-RestMethod "$ApiUrl/health" -TimeoutSec 5
    Write-Host "API alcanzable en $ApiUrl ($($health.status))." -ForegroundColor Green
} catch {
    Write-Host "AVISO: no se pudo contactar $ApiUrl/health. Revise la IP, que la API esté corriendo y el firewall del backend." -ForegroundColor Yellow
}

# Configuración en tiempo de ejecución que lee el navegador (no hace falta recompilar).
@{ ApiBaseUrl = $ApiUrl } | ConvertTo-Json | Out-File -Encoding utf8 (Join-Path $web 'wwwroot\appsettings.json')
Write-Host "Frontend configurado para usar $ApiUrl"
Write-Host "Abra en este navegador: http://localhost:$Port" -ForegroundColor Green

Set-Location $web
dotnet run --urls "http://0.0.0.0:$Port"
