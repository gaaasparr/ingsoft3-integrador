# =====================================================================================
# Crea en Azure todo lo que necesita el pipeline. Se corre UNA vez, a mano:
#     .\infra\crear-recursos-azure.ps1
# (o copiando bloque por bloque en una terminal de PowerShell con `az login` hecho)
#
# Crea:  grupo de recursos, ACR, plan Linux, 4 App Services (API/front x QA/PROD),
#        Azure SQL con 2 bases (QA y PROD) y el service principal del pipeline.
# Al final copia al portapapeles, de a uno, los valores para los GitHub Secrets.
#
# Pensado para correrse UNA vez. Si falla a la mitad, corregí el problema y corré a mano
# los bloques que faltan (cada bloque está numerado). Ojo: volver a correr el bloque 7
# genera otra contraseña de SQL, y el 8 genera otra credencial del service principal.
# Costo aproximado: ~USD 28/mes (ACR + plan B1 + 2 bases), descontado primero del crédito.
# La suscripción es de pago por uso: lo que exceda el crédito (o quede prendido después
# de que venza) se cobra a la tarjeta. Borrar todo al terminar:
#     az group delete --name GasparUCC-Integrador --yes
# =====================================================================================

# ---------- Nombres: TIENEN que coincidir con el bloque env: de .github/workflows/ci-cd.yml ----------
$ResourceGroupName             = 'GasparUCC-Integrador'
$location                      = 'brazilsouth'   # región del grupo de recursos y del ACR

# Región y tamaño de los App Services y de SQL. La CUOTA de App Service es por región:
# si el plan falla con "Operation cannot be completed without additional quota",
# probá otra región (eastus2, centralus, westus3, eastus...) o el SKU F1 (gratis, ver abajo).
$appLocation                   = 'eastus2'
# B1: con la suscripción en pago por uso, B1 tiene cuota (30) en eastus2 pero F1 sigue en 0.
# (En la prueba gratuita ambos estaban en 0.) Costo: ~USD 13/mes, descontado del crédito.
$appServiceSku                 = 'B1'   # 'B1' (~USD 13/mes, con Always On) o 'F1' (gratis, si hubiera cuota)
$acrName                       = 'gasparbibliotecaacr'   # solo minúsculas y números, único en Azure
$AppServicePlanLinux           = 'LinuxAppPlan01'
$WebAppApiNameContainersQA     = 'gr-biblioteca-api-qa'
$WebAppFrontNameContainersQA   = 'gr-biblioteca-front-qa'
$WebAppApiNameContainersPROD   = 'gr-biblioteca-api-prod'
$WebAppFrontNameContainersPROD = 'gr-biblioteca-front-prod'

# ---------- Nombres que solo usa este script ----------
$sqlServerName = 'gaspar-biblioteca-sql'   # único en Azure (<nombre>.database.windows.net)
$sqlAdminUser  = 'sqladmin'                # "sa" y "admin" están reservados en Azure SQL
$dbQA          = 'biblioteca-qa'
$dbPROD        = 'biblioteca-prod'
$spName        = 'gh-biblioteca-cicd'      # identidad con la que el pipeline entra a Azure

$webApps = @($WebAppApiNameContainersQA, $WebAppFrontNameContainersQA,
             $WebAppApiNameContainersPROD, $WebAppFrontNameContainersPROD)

# Ejecuta az y corta el script si falla (az escribe avisos en stderr aunque todo salga bien,
# por eso se mira el código de salida y no stderr).
function Invoke-Az {
    $salida = az @args
    if ($LASTEXITCODE -ne 0) { throw "Falló: az $args" }
    return $salida
}

function Write-Paso($texto) { Write-Host "`n==> $texto" -ForegroundColor Cyan }

# =====================================================================================
# 1. Sesión y suscripción
# =====================================================================================
Write-Paso 'Suscripción activa (si no es la correcta: az account set --subscription <id>)'
az account show --query "{suscripcion:name, id:id, usuario:user.name}" -o table
if ($LASTEXITCODE -ne 0) { throw 'No hay sesión: corré  az login  y volvé a ejecutar el script.' }

# =====================================================================================
# 2. Verificar que los nombres globales estén libres (ACR, App Services, SQL Server)
#    Si alguno está tomado, cambiá el nombre ACÁ y en el env: de ci-cd.yml.
# =====================================================================================
Write-Paso 'Verificando nombres disponibles'
$yaExiste = (az acr show --name $acrName --query name -o tsv 2>$null)
if (-not $yaExiste) {
    $libre = Invoke-Az acr check-name --name $acrName --query nameAvailable -o tsv
    if ($libre -ne 'true') { throw "El nombre de ACR '$acrName' está tomado." }
}
# Un App Service o SQL Server existente tiene DNS propio: si el nombre resuelve, está tomado
# (o ya lo creaste vos en una corrida anterior; en ese caso az lo reutiliza).
foreach ($host_ in ($webApps | ForEach-Object { "$_.azurewebsites.net" }) + "$sqlServerName.database.windows.net") {
    if (Resolve-DnsName $host_ -ErrorAction SilentlyContinue) {
        Write-Host "   $host_ ya existe (¿es tuyo de una corrida anterior? si no, cambiá el nombre)" -ForegroundColor Yellow
    } else {
        Write-Host "   $host_ libre"
    }
}

# =====================================================================================
# 3. Proveedores de recursos + grupo de recursos.
#    Una suscripción nueva tiene que "registrar" cada tipo de servicio antes de crear el
#    primero (el Portal lo hace solo; az no). Si ya está registrado, no hace nada.
#    --wait: espera a que termine (puede tardar 1-2 minutos cada uno).
# =====================================================================================
foreach ($proveedor in @('Microsoft.ContainerRegistry', 'Microsoft.Web', 'Microsoft.Sql')) {
    Write-Paso "Registrando proveedor $proveedor"
    Invoke-Az provider register --namespace $proveedor --wait -o none
}

# Grupo de recursos: contiene todo, así se borra con un solo comando.
Write-Paso "Grupo de recursos $ResourceGroupName"
Invoke-Az group create --name $ResourceGroupName --location $location -o none

# =====================================================================================
# 4. Azure Container Registry (Basic). El usuario admin queda DESHABILITADO:
#    los App Services bajan las imágenes con su identidad administrada (rol AcrPull).
# =====================================================================================
Write-Paso "Azure Container Registry $acrName"
Invoke-Az acr create --resource-group $ResourceGroupName --name $acrName --sku Basic --admin-enabled false -o none
$acrId = Invoke-Az acr show --name $acrName --query id -o tsv

# =====================================================================================
# 5. Plan de App Service Linux: los 4 App Services comparten esta máquina.
#    SKU según $appServiceSku (B1; ver arriba por qué no F1).
# =====================================================================================
Write-Paso "Plan Linux $AppServicePlanLinux ($appServiceSku en $appLocation)"
Invoke-Az appservice plan create --resource-group $ResourceGroupName --name $AppServicePlanLinux `
    --location $appLocation --is-linux --sku $appServiceSku -o none

# =====================================================================================
# 6. Los 4 App Services (API/front x QA/PROD).
#    - Arrancan con una imagen de relleno (nginx); el pipeline les pone la imagen real.
#    - Identidad administrada del sistema con rol AcrPull sobre el ACR (bajar imágenes sin contraseña).
#    - acr-use-identity: que use esa identidad para el pull.
#    - Always On: el contenedor no se "duerme" (menos cold start en Cypress).
#    - HTTPS only: redirige http -> https.
# =====================================================================================
foreach ($app in $webApps) {
    Write-Paso "App Service $app"
    Invoke-Az webapp create --resource-group $ResourceGroupName --plan $AppServicePlanLinux --name $app `
        --container-image-name 'nginx:alpine' --https-only true `
        --assign-identity '[system]' --role AcrPull --scope $acrId -o none
    # Always On no existe en F1: solo se activa en B1 o superior.
    $alwaysOn = if ($appServiceSku -eq 'F1') { 'false' } else { 'true' }
    Invoke-Az webapp config set --resource-group $ResourceGroupName --name $app `
        --acr-use-identity true --acr-identity '[system]' --always-on $alwaysOn -o none
}

# =====================================================================================
# 7. Azure SQL: 1 servidor lógico, 2 bases SEPARADAS (QA y PROD).
#    La contraseña se genera acá y NO se guarda en ningún archivo: solo va a GitHub Secrets.
#    Las tablas las crea la API al arrancar (Database.Migrate()).
# =====================================================================================
Write-Paso "Azure SQL Server $sqlServerName"
# Solo letras, números y símbolos que no rompen una connection string (sin ; = ' ").
$sqlPassword = 'Bib' + [guid]::NewGuid().ToString('N').Substring(0, 16) + '!Aa9'
# Misma región que los App Services: cada consulta de la API viaja menos.
Invoke-Az sql server create --resource-group $ResourceGroupName --name $sqlServerName --location $appLocation `
    --admin-user $sqlAdminUser --admin-password $sqlPassword -o none

# 0.0.0.0 - 0.0.0.0 = regla especial "permitir servicios de Azure": deja entrar a los App Services.
# (No abre la base a internet; para conectarte desde tu PC agregá una regla con tu IP.)
Invoke-Az sql server firewall-rule create --resource-group $ResourceGroupName --server $sqlServerName `
    --name AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none

foreach ($db in @($dbQA, $dbPROD)) {
    Write-Paso "Base de datos $db (Basic, 5 DTU)"
    Invoke-Az sql db create --resource-group $ResourceGroupName --server $sqlServerName --name $db `
        --service-objective Basic --backup-storage-redundancy Local -o none
}

function Get-ConnectionString($db) {
    "Server=tcp:$sqlServerName.database.windows.net,1433;Initial Catalog=$db;User ID=$sqlAdminUser;Password=$sqlPassword;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
}

# =====================================================================================
# 8. Service principal para GitHub Actions (secret AZURE_CREDENTIALS).
#    Rol Contributor SOLO sobre este grupo de recursos: puede subir imágenes al ACR y
#    configurar los App Services, pero no toca nada más de la suscripción.
# =====================================================================================
Write-Paso "Service principal $spName (Contributor sobre $ResourceGroupName)"
$rgId = Invoke-Az group show --name $ResourceGroupName --query id -o tsv
# --json-auth: genera el JSON que espera azure/login (az avisa que está deprecado; sigue funcionando).
$azureCredentials = (Invoke-Az ad sp create-for-rbac --name $spName --role Contributor --scopes $rgId --json-auth) -join "`n"

# =====================================================================================
# 9. Valores para GitHub Secrets: se copian al portapapeles DE A UNO (no quedan en pantalla).
#    Dónde pegar cada uno: ver infra/configurar-github.md
# =====================================================================================
Write-Paso 'Listo. Ahora los GitHub Secrets (ver infra/configurar-github.md)'
$secretos = [ordered]@{
    'AZURE_CREDENTIALS  (secret del repositorio)'           = $azureCredentials
    'CNN_STRING_QA      (secret del repositorio)'           = Get-ConnectionString $dbQA
    'CNN_STRING_PROD    (secret del environment production)' = Get-ConnectionString $dbPROD
}
foreach ($nombre in $secretos.Keys) {
    Read-Host "`nPresioná Enter para copiar $nombre al portapapeles"
    Set-Clipboard -Value $secretos[$nombre]
    Write-Host "   Copiado. Pegalo en GitHub antes de seguir." -ForegroundColor Green
}
Set-Clipboard -Value ' '   # limpia el portapapeles
Write-Host "`nPortapapeles limpio. Si perdiste algún valor, se puede regenerar (ver configurar-github.md)." -ForegroundColor Green
