# ingsoft3-integrador: Biblioteca

Trabajo integrador de **Ingeniería del Software 3** (UCC).

Una app chica, **Biblioteca** (libros y préstamos), con tests en tres niveles y un pipeline de CI/CD en **GitHub Actions**. El pipeline construye, testea, publica imágenes Docker en **Azure Container Registry** y despliega en **Azure App Service**, primero en QA y después en PROD con aprobación manual.

Cada decisión, con sus alternativas y el porqué, está en **[decisiones.md](decisiones.md)**.
Los 35 test cases (unitarios e integración), con su escenario, resultado esperado y la regla que cubren, están en **[TEST-CASES.md](TEST-CASES.md)**.

---

## Índice

- [La app](#la-app)
- [Estructura del repo](#estructura-del-repo)
- [Requisitos](#requisitos)
- [Levantar todo local (un comando)](#levantar-todo-local-un-comando)
- [Correr los tests](#correr-los-tests)
- [Desarrollo sin Docker](#desarrollo-sin-docker)
- [Pipeline CI/CD](#pipeline-cicd)
- [Azure y GitHub (configuración inicial)](#azure-y-github-configuración-inicial)
- [Problemas comunes](#problemas-comunes)

---

## La app

| Capa | Tecnología | Carpeta |
|---|---|---|
| API | .NET 8 Web API + EF Core 8 + SQL Server | `BibliotecaApi/` |
| Tests back | xUnit + Moq + EF Core InMemory | `BibliotecaApi.Tests/` |
| Front | Angular 22 (standalone, zoneless) | `BibliotecaAngular/` |
| Tests front | Jasmine + Karma (ChromeHeadless), JUnit + cobertura lcov | `BibliotecaAngular/src/**/*.spec.ts` |
| Tests de integración | Cypress (JUnit) | `BibliotecaAngular/cypress/` |

**Entidades:** `Libro` (Id, Titulo, Autor, Stock) y `Prestamo` (Id, LibroId, Socio, FechaPrestamo, FechaDevolucion, Devuelto).

**Reglas de negocio** (en `BibliotecaApi/Services/PrestamoService.cs`):
- No se presta un libro con stock 0.
- Un socio no puede tener más de 3 préstamos activos.
- `FechaDevolucion = FechaPrestamo + 14 días`.
- Al prestar baja el stock; al devolver sube. Un préstamo no se puede devolver dos veces.

**Endpoints:**

| Método | Ruta | Qué hace |
|---|---|---|
| GET / POST | `/api/libros` | Listar / crear libros |
| GET | `/api/libros/{id}` | Un libro |
| GET / POST | `/api/prestamos` | Listar / prestar (`{ libroId, socio }`) |
| POST | `/api/prestamos/{id}/devolver` | Devolver |
| GET | `/api/version` | Commit desplegado (lo usa el pipeline) |

Swagger: `/swagger`. Si se rompe una regla de negocio responde **400** con `{ "mensaje": "..." }`, y si no existe el recurso, **404**.

---

## Estructura del repo

```
.github/workflows/ci-cd.yml   Pipeline (BuildDotnet, BuildAngular, DockerBuildAndPush, Deploy QA, IntegrationTests, Deploy PROD)
BibliotecaApi/                API: Controllers -> Services (reglas) -> Repositories (EF Core) + Migrations/
BibliotecaApi.Tests/          Tests unitarios: servicio (Moq), repositorios (InMemory), controller
BibliotecaAngular/            Front + tests Karma + Cypress (cypress/e2e)
docker/api/dockerfile         Imagen de la API a partir del artefacto publicado (drop-back)
docker/front/dockerfile       Imagen nginx a partir del build de Angular (drop-front); API_URL en runtime
docker-compose.yml            SQL Server + API + front para desarrollo local
levantar.ps1                  Publica los artefactos y levanta el compose (un solo comando)
infra/                        Comandos az para crear Azure + guía de secrets/environments de GitHub
decisiones.md                 Por qué de cada decisión
referencia/                   Pipeline de Azure DevOps y TP08 (punto de partida)
```

---

## Requisitos

| Herramienta | Versión | Para qué |
|---|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/8.0) | **8.0** | API y tests del back |
| [Node.js](https://nodejs.org) | 22.22+ (o 24+) | Front, Karma y Cypress |
| [Docker Desktop](https://www.docker.com/products/docker-desktop) | con `docker compose` | Levantar todo local |
| Chrome **o** Edge | – | Karma (ChromeHeadless) y Cypress |
| [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) | 2.60+ | Solo para crear los recursos de Azure |

Con el SDK 8 instalado:
```powershell
winget install Microsoft.DotNet.SDK.8
```

---

## Levantar todo local (un comando)

Desde la raíz del repo, con Docker Desktop abierto:

```powershell
.\levantar.ps1
```

Qué hace, en el mismo orden que el pipeline:
1. Si no existe `.env`, lo crea con una contraseña aleatoria para SQL Server (ver `.env.example`; `.env` no se versiona).
2. `dotnet publish` → `artifacts/drop-back` (= artefacto `drop-back`).
3. `npm run build` → `BibliotecaAngular/dist/biblioteca-angular/browser` (= artefacto `drop-front`).
4. `docker compose up -d --build --wait`: SQL Server, API y front. La API espera a que SQL esté sano y aplica las migraciones al arrancar.

| Qué | URL |
|---|---|
| Front | http://localhost:8080 |
| API (Swagger) | http://localhost:5000/swagger |
| SQL Server | `localhost,1433` (usuario `sa`, contraseña en `.env`) |

Para bajar todo (SQL no tiene volumen, así que **se borran los datos**):
```powershell
docker compose down
```

> Si PowerShell dice *"running scripts is disabled on this system"*, habilitá los scripts solo para esa terminal y volvé a correr `.\levantar.ps1`:
> ```powershell
> Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
> ```

---

## Correr los tests

### Unitarios del back (xUnit + Moq + InMemory): 18 tests

```powershell
dotnet test Biblioteca.sln
```

Con cobertura y resultados en `.trx`, igual que el pipeline:
```powershell
dotnet test Biblioteca.sln -c Release --logger trx --results-directory TestResults --settings coverage.runsettings --collect:"XPlat Code Coverage"
```
`coverage.runsettings` excluye de la cobertura las migraciones de EF Core, que son código generado.

### Unitarios del front (Jasmine + Karma): 12 tests

Desde `BibliotecaAngular/`:
```powershell
npm ci
```
```powershell
npm run test:ci
```
- Resultados JUnit: `test-results/test-results.xml`
- Cobertura: `coverage/lcov.info` y el reporte HTML en `coverage/lcov-report/index.html`

Si no tenés Chrome, Karma puede usar Edge (también es Chromium):
```powershell
$env:CHROME_BIN = "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
```

### Integración (Cypress): 5 tests

Necesitan el stack levantado (`.\levantar.ps1`). Cada test crea sus propios datos, así que no dependen de lo que haya en la base. Desde `BibliotecaAngular/`:

```powershell
npx cypress run --browser edge
```

Contra otro ambiente (por ejemplo QA):
```powershell
npx cypress run --browser edge --env baseUrl=https://gr-biblioteca-front-qa.azurewebsites.net
```

Para verlos en el navegador mientras corren:
```powershell
npx cypress open
```

Resultados JUnit en `cypress/results/*.xml`.

---

## Desarrollo sin Docker

La API necesita un SQL Server. Lo más simple es usar solo el de compose:

```powershell
docker compose up -d db
```

Después, la API con la connection string por variable de entorno (la contraseña es la de `.env`):
```powershell
$env:ConnectionStrings__DefaultConnection = "Server=localhost,1433;Database=BibliotecaDb;User Id=sa;Password=<la de .env>;TrustServerCertificate=True"
```
```powershell
dotnet run --project BibliotecaApi --urls http://localhost:5000
```

Y el front con recarga automática en http://localhost:4200, desde `BibliotecaAngular/`:
```powershell
npm start
```

**URL de la API en el front** (mismo mecanismo que el TP08): `npm start` y `npm run build` corren antes `src/generate-env.js`, que escribe `public/assets/env.js` con `window['env'] = { apiUrl: ... }` (toma la variable `API_URL`, o `http://localhost:5000` por defecto). En el contenedor nginx ese archivo se reescribe al arrancar con el `API_URL` del App Service, así que la misma imagen sirve para QA y PROD.

**Nueva migración de EF Core** (si cambia el modelo):
```powershell
dotnet tool restore
```
```powershell
dotnet ef migrations add <Nombre> --project BibliotecaApi
```
`Program.cs` exige una connection string. Para generar migraciones alcanza con definir cualquiera, porque no se conecta.

---

## Pipeline CI/CD

Archivo: [.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml). Tiene la misma estructura y los mismos nombres que mi pipeline de Azure DevOps ([referencia/azure-pipelines.yml](referencia/azure-pipelines.yml)), y cada step comentado con su equivalente `# ADO:`.

```
BuildDotnet ─┐
             ├─> DockerBuildAndPush ─> DeployImagesToAppServiceQA ─> IntegrationTests ─> DeployImagesToAppServicePROD
BuildAngular ┘                                                                            (aprobación manual)
```

| Evento | Qué corre |
|---|---|
| **Pull request** a `main` | Solo `BuildDotnet` + `BuildAngular` (build + tests unitarios). Son los checks obligatorios para mergear. |
| **Push** a `main`, con `AZURE_DEPLOY_ENABLED=true` | Todo: imágenes → QA → Cypress contra QA → (aprobación) → PROD |
| **Push** a `main`, sin esa variable (hoy) | Build + tests unitarios + **`IntegrationTestsLocal`**: levanta SQL Server, API y front con docker-compose dentro del runner y corre Cypress. La contraseña de SQL sale del secret `MSSQL_SA_PASSWORD`. |

Puntos clave (detalle en [decisiones.md](decisiones.md)):
- **Imágenes desde artefactos:** el build publica `drop-back`/`drop-front` y las imágenes se construyen con esos binarios, los mismos que pasaron los tests.
- **Tag = `github.sha`**, no `latest`: PROD recibe exactamente la imagen que se probó en QA.
- **Sin `continue-on-error`:** un test que falla corta el pipeline. Los reportes se publican con `dorny/test-reporter` en el resumen de cada job (pestaña *Summary* de la corrida) y la cobertura se sube como artefacto.
- **Antes de Cypress, el pipeline espera** a que QA responda con el commit nuevo (`/api/version` y `assets/env.js`), para no testear la versión anterior.
- **PROD** depende de `IntegrationTests`, usa el environment `production` con required reviewers y tiene su propia base.
- **Cero secretos en el repo:** `AZURE_CREDENTIALS`, `CNN_STRING_QA` y `CNN_STRING_PROD` van en GitHub Secrets.

---

## Azure y GitHub (configuración inicial)

Se hace **una vez**, a mano. El pipeline no crea recursos, solo los actualiza.

1. **Azure:** [infra/crear-recursos-azure.ps1](infra/crear-recursos-azure.ps1) crea el grupo de recursos, el ACR, el plan Linux, los 4 App Services (con identidad administrada para bajar imágenes del ACR), Azure SQL con 2 bases (QA y PROD) y el service principal del pipeline.
   ```powershell
   az login
   ```
   ```powershell
   .\infra\crear-recursos-azure.ps1
   ```
2. **GitHub:** secrets, environments (`qa`, `production` con aprobación) y protección de `main`. Paso a paso en [infra/configurar-github.md](infra/configurar-github.md).

Costo aproximado: unos USD 28/mes (ACR + plan B1 + 2 bases SQL), descontados primero del crédito de la suscripción. Lo que lo exceda se cobra a la tarjeta, así que conviene borrar todo al terminar:
```powershell
az group delete --name GasparUCC-Integrador --yes
```

---

## Problemas comunes

| Síntoma | Causa / solución |
|---|---|
| `running scripts is disabled on this system` | Política de ejecución de PowerShell. Corré `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` en esa terminal. |
| `dotnet test`: *framework 'Microsoft.NETCore.App', version '8.0.0' not found* | Falta el runtime de .NET 8: `winget install Microsoft.DotNet.SDK.8` (o, para salir del paso, `$env:DOTNET_ROLL_FORWARD='Major'`). |
| Karma: *No binary for ChromeHeadless browser* | No hay Chrome: definí `CHROME_BIN` apuntando a Edge (ver arriba). |
| La API no arranca: *Falta la connection string* | Definí `ConnectionStrings__DefaultConnection` (compose ya lo hace). |
| El front muestra *No se pudo conectar con la API* | La API no está levantada, o su `CorsAllowedOrigins` no incluye el origen del front. |
| `docker compose up`: *Definí MSSQL_SA_PASSWORD* | Falta `.env`. `.\levantar.ps1` lo crea, o copiá `.env.example`. |
| az: `MissingSubscriptionRegistration` | El proveedor no está registrado en la suscripción. El script ya lo registra (`az provider register`). |
| az: `Operation cannot be completed without additional quota` | Cuota de App Service en 0 para esa región. Probá otra `$appLocation`, el SKU `F1`, o pedí cuota en el Portal (*Quotas → App Service*). |
