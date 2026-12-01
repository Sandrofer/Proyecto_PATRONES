# Prepara Odoo 20 para el POS (computadora BACKEND). Se puede ejecutar varias veces sin problema.
#  1. Crea docker/.env con una contraseña aleatoria de PostgreSQL (solo la primera vez).
#  2. Inicia Odoo + PostgreSQL con Docker.
#  3. Crea la base "pos" con point_of_sale (solo la primera vez).
#  4. Ejecuta docker/setup/setup_pos.py: impuesto, productos, método de pago, POS, sesión y usuario de integración.
#  5. Guarda la API key de Odoo y el id del POS en dotnet user-secrets (nunca en Git).
$ErrorActionPreference = 'Continue'  # las herramientas nativas escriben su progreso en stderr
$root = Split-Path $PSScriptRoot -Parent
$docker = Join-Path $root 'docker'
$api = Join-Path $root 'backend\src\Pos.Api'

# Si no existe docker/.env, se crea con una contraseña de PostgreSQL generada al azar.
$envFile = Join-Path $docker '.env'
if (-not (Test-Path $envFile)) {
    $bytes = New-Object byte[] 18
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $pwd = [Convert]::ToBase64String($bytes) -replace '[+/=]', 'x'
    "POSTGRES_PASSWORD=$pwd" | Out-File -Encoding ascii $envFile
    Write-Host "Creado docker/.env"
}
# Se lee la contraseña de PostgreSQL desde docker/.env.
$dbPassword = ((Get-Content $envFile | Where-Object { $_ -like 'POSTGRES_PASSWORD=*' }) -split '=', 2)[1]

# Se levantan los contenedores de Odoo y PostgreSQL.
Write-Host "Iniciando Odoo y PostgreSQL..."
docker compose -f (Join-Path $docker 'docker-compose.yml') --project-directory $docker up -d
if ($LASTEXITCODE -ne 0) { throw "docker compose falló. ¿Está Docker Desktop abierto?" }

# Parámetros de conexión a PostgreSQL para los comandos de Odoo.
$dbArgs = "--db_host=db --db_user=odoo --db_password=$dbPassword"

# Si la base "pos" no existe, se crea instalando point_of_sale y stock (sin datos de demostración).
$exists = docker exec pos-odoo-db psql -U odoo -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='pos'"
if ($exists -ne '1') {
    Write-Host "Creando la base 'pos' con point_of_sale (tarda unos minutos)..."
    docker exec pos-odoo-web bash -c "odoo $dbArgs -d pos -i point_of_sale,stock --without-demo=True --stop-after-init --no-http --log-level=warn"
    if ($LASTEXITCODE -ne 0) { throw "No se pudo crear la base de Odoo." }
}

# Módulo propio que bloquea el login del POS tras 3 intentos fallidos (si ya está instalado no cambia nada).
Write-Host "Instalando el módulo pos_login_lock..."
docker exec pos-odoo-web bash -c "odoo $dbArgs -d pos -i pos_login_lock --stop-after-init --no-http --log-level=warn"
if ($LASTEXITCODE -ne 0) { throw "No se pudo instalar el módulo pos_login_lock." }
# Se reinicia Odoo para que el servidor en ejecución cargue el módulo.
docker restart pos-odoo-web | Out-Null

# Se copia y ejecuta el script de configuración dentro de Odoo; devuelve un JSON con los ids creados.
Write-Host "Configurando productos, impuestos, POS, sesión y usuario de integración..."
docker cp (Join-Path $docker 'setup\setup_pos.py') pos-odoo-web:/tmp/setup_pos.py | Out-Null
$output = docker exec pos-odoo-web bash -c "odoo shell $dbArgs -d pos --no-http --log-level=error < /tmp/setup_pos.py"
$line = $output | Where-Object { $_ -like 'SETUP_RESULT=*' } | Select-Object -Last 1
if (-not $line) { $output | Select-Object -Last 15; throw "El script de configuración de Odoo falló." }
$result = $line.Substring('SETUP_RESULT='.Length) | ConvertFrom-Json

# Se guardan en user-secrets de la API: la API key de Odoo, el id del POS y (si falta) la clave de firma de los tokens.
Push-Location $api
try {
    dotnet user-secrets set "Odoo:ApiKey" $result.api_key | Out-Null
    dotnet user-secrets set "Odoo:PosConfigId" "$($result.pos_config_id)" | Out-Null
    $hasJwt = dotnet user-secrets list | Select-String 'Jwt:SigningKey'
    if (-not $hasJwt) {
        $bytes = New-Object byte[] 48
        [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
        dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) | Out-Null
    }
} finally { Pop-Location }

# Resumen final.
Write-Host ""
Write-Host "Odoo listo:" -ForegroundColor Green
Write-Host "  POS:      $($result.pos_config_id)  sesión $($result.pos_session_name) ($($result.pos_session_state))"
Write-Host "  Efectivo: método de pago $($result.cash_payment_method_id)"
Write-Host "  Productos: $($result.products | ConvertTo-Json -Compress)"
Write-Host "  API key guardada en user-secrets (no en el repositorio)."
Write-Host "Cajeros: créelos en Odoo (Ajustes > Usuarios) con permiso 'Punto de venta / Usuario'."
