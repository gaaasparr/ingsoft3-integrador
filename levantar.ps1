# Levanta TODO local con un solo comando:  .\levantar.ps1
#
# Por qué existe: los Dockerfiles (igual que en el pipeline) NO compilan, copian artefactos
# ya publicados. Así que antes de `docker compose up` hay que generar esos artefactos,
# exactamente como lo hacen los jobs BuildDotnet y BuildAngular.

Set-Location $PSScriptRoot

# Corta el script si un comando externo (dotnet, npm, docker) falla.
# Se mira el código de salida ($LASTEXITCODE) y no stderr, porque docker y npm escriben
# su progreso en stderr aunque todo salga bien.
function Invoke-Paso($descripcion, [scriptblock]$comando) {
    Write-Host "==> $descripcion" -ForegroundColor Cyan
    & $comando
    if ($LASTEXITCODE -ne 0) { throw "Falló: $descripcion" }
}

# 1. Contraseña de SQL Server en .env (no versionado). Si no existe, se genera una al azar.
if (-not (Test-Path .env)) {
    $clave = 'Dev_' + [guid]::NewGuid().ToString('N').Substring(0, 12) + 'Aa1!'
    "MSSQL_SA_PASSWORD=$clave" | Out-File .env -Encoding ascii
    Write-Host "==> Creado .env con una contraseña aleatoria para SQL Server" -ForegroundColor Cyan
}

# 2. Artefacto del back (= drop-back del pipeline)
Invoke-Paso 'Publicando la API (artifacts/drop-back)' {
    dotnet publish BibliotecaApi -c Release -o artifacts/drop-back
}

# 3. Artefacto del front (= drop-front del pipeline)
if (-not (Test-Path BibliotecaAngular/node_modules)) {
    Invoke-Paso 'Instalando dependencias del front' { npm --prefix BibliotecaAngular ci }
}
Invoke-Paso 'Compilando el front (dist/biblioteca-angular/browser)' {
    npm --prefix BibliotecaAngular run build
}

# 4. Imágenes + contenedores. --wait espera a que SQL Server esté sano.
Invoke-Paso 'Levantando SQL Server, API y front' {
    docker compose up -d --build --wait
}

Write-Host ''
Write-Host 'Listo:' -ForegroundColor Green
Write-Host '  Front:   http://localhost:8080'
Write-Host '  Swagger: http://localhost:5000/swagger'
Write-Host '  Bajar:   docker compose down   (borra los datos)'
