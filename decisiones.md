# Decisiones del trabajo integrador

Formato: **Decisión / Alternativas / Por qué / Qué cambié respecto a los TPs** (cuando aplica).

## Resumen: correcciones obligatorias respecto al pipeline viejo

| Corrección | Cómo quedó | Decisión |
|---|---|---|
| Cero secretos en el repo | Connection strings y credencial de Azure en GitHub Secrets (`AZURE_CREDENTIALS`, `CNN_STRING_QA`, `CNN_STRING_PROD`). `appsettings.json` sin connection string. `.env` local no versionado. ACR sin contraseñas (identidad administrada). | 6, 37, 42, 44 |
| Tag de imagen = `github.sha` | `imageTag: ${{ github.sha }}`. PROD recibe la misma imagen que QA. | 30 |
| Sin `continueOnError` en tests | Ningún step de test lo tiene; un test que falla corta el pipeline. | 31 |
| PROD depende de IntegrationTests | `needs: IntegrationTests` + espera de versión antes de Cypress. | 34, 35 |
| Environment `production` con aprobación manual | Required reviewers, sin self-review bloqueado, solo desde `main`. | 34, 44 |
| QA y PROD con bases separadas | `biblioteca-qa` y `biblioteca-prod`. Cypress solo corre contra QA. | 41 |
| PR = build + unitarios; push = completo | `if: github.event_name == 'push'` en `DockerBuildAndPush`. | 29 |
| Informes con dorny/test-reporter; cobertura como artefacto | xUnit (`.trx`), Karma y Cypress (JUnit). `coverage-back` / `coverage-front`. | 31 |

**Otros errores del pipeline viejo que corregí de paso:**
- `WebAppApiNameContainersPROD` tenía el mismo nombre que el front de PROD (decisión 34).
- La connection string se imprimía con `echo` en el log (decisiones 6 y 38).
- El `if` que verificaba si existía el App Service del front estaba mal escrito (decisión 36).
- Hacía falta `ExtractFiles@1` para descomprimir el zip de la API (decisión 32).

## Índice por fase
1. [Backend + tests unitarios](#fase-1-backend--tests-unitarios): 1 a 10
2. [Frontend Angular + Jasmine](#fase-2-frontend-angular--tests-jasmine): 11 a 18
3. [Dockerfiles + docker-compose](#fase-3-dockerfiles--docker-compose): 19 a 23
4. [Cypress](#fase-4-tests-de-integración-con-cypress): 24 a 27
5. [GitHub Actions](#fase-5-pipeline-de-github-actions-githubworkflowsci-cdyml): 28 a 38
6. [Azure + GitHub](#fase-6-recursos-de-azure-y-configuración-de-github): 39 a 45
7. [Documentación y pendientes](#fase-7-documentación-y-pendientes): 46 a 47

---

## Fase 1: Backend + tests unitarios

### 1. Capas: Controller → Service → Repository
- **Decisión:** los controllers no tocan EF Core. `PrestamosController` llama a `PrestamoService` (reglas de negocio), que usa `ILibroRepository` / `IPrestamoRepository`.
- **Alternativas:** que el controller use el `DbContext` directo, o que el servicio use el `DbContext` directo.
- **Por qué:** si el servicio dependiera del `DbContext`, para testear las reglas necesitaría una base. Con interfaces de repositorio lo mockeo con Moq y el test prueba **solo la regla**. Además es lo que pide la consigna ("capa de servicio, para testear con mocks").
- **Qué cambié respecto a los TPs:** en el TP (EmployeeCrud) el controller usaba el contexto directo y no había reglas de negocio que aislar.

### 2. Libros sin servicio
- **Decisión:** `LibrosController` usa `ILibroRepository` directo, sin `LibroService`.
- **Alternativas:** crear un `LibroService` "por simetría".
- **Por qué:** libros solo lista y crea, y no tiene reglas. Un servicio sería un pasamanos que delega todo al repositorio, o sea sobreingeniería. La validación (título y autor obligatorios, stock ≥ 0) la hacen los DataAnnotations y `[ApiController]` devuelve 400 automáticamente.

### 3. Errores de negocio con una excepción propia
- **Decisión:** `ReglaNegocioException` → el controller la traduce a **400**. `KeyNotFoundException` → **404**. Cualquier otra excepción → 500.
- **Alternativas:** devolver un objeto `Resultado { Ok, Error }` desde el servicio; middleware global de excepciones.
- **Por qué:** es lo más simple de leer y de testear (`Assert.ThrowsAsync<ReglaNegocioException>`). Un try/catch en 2 endpoints no justifica un middleware.

### 4. Cómo se implementó cada regla
| Regla | Dónde | Test que la cubre |
|---|---|---|
| No se presta con Stock 0 | `PrestarAsync`: `if (libro.Stock <= 0)` | `PrestarAsync_LibroSinStock_LanzaReglaNegocioException` |
| Máx. 3 préstamos activos | `CountActivosBySocioAsync` + `if (activos >= 3)` | `..._SocioConTresPrestamosActivos_...` y el caso límite `..._SocioConDosPrestamosActivos_CreaElPrestamo` |
| Devolución = préstamo + 14 días | `ahora.AddDays(14)` | `PrestarAsync_DatosValidos_FechaDevolucionEsCatorceDiasDespues` |
| Prestar baja stock / devolver sube | `libro.Stock--` / `libro.Stock++` | `..._BajaElStockEnUno` y `DevolverAsync_PrestamoActivo_SubeElStockYMarcaDevuelto` |

Agregado: no se puede devolver dos veces el mismo préstamo (sumaría stock de más).

### 5. Tres niveles de test en el back
- **Decisión:** (a) servicio con Moq, (b) repositorios con EF Core InMemory, (c) controller con el servicio mockeado.
- **Por qué:** cada test prueba una sola cosa. Con Moq pruebo la lógica, con InMemory pruebo que las consultas LINQ (ej: contar solo activos de un socio) sean correctas, y en el controller pruebo que las excepciones se traduzcan al código HTTP correcto.
- **Limitación conocida:** InMemory no es SQL Server (no valida claves foráneas ni traduce SQL). Lo real se prueba en los tests de integración con Cypress contra QA.
- Nombres `Metodo_Escenario_ResultadoEsperado` y patrón AAA, con comentarios `// Arrange / Act / Assert`.

### 6. Connection string fuera del repo
- **Decisión:** `appsettings.json` **no** tiene connection string. La API la lee de `ConnectionStrings__DefaultConnection` (variable de entorno) y, si falta, arranca con un error claro.
- **Alternativas:** dejar una connection string de desarrollo en `appsettings.Development.json`.
- **Por qué:** con "cero secretos en el repo" no hay excepciones, y fallar de entrada es mejor que conectarse a cualquier lado. El nombre de la variable es el mismo que usaba el pipeline viejo, así el deploy no cambia.
- **Qué cambié respecto a los TPs:** en el TP la connection string estaba en `appsettings.json` y el pipeline además la imprimía con `echo` en los logs.

### 7. Migraciones de EF Core aplicadas al arrancar (`Database.Migrate()`)
- **Decisión:** el esquema se define con migraciones (`BibliotecaApi/Migrations/`, la primera es `Inicial`). La API ejecuta `db.Database.Migrate()` al arrancar: crea la base si no existe y aplica las migraciones pendientes.
- **Alternativas:**
  - `EnsureCreated()`: era lo que tenía al principio. Es más simple, pero no actualiza un esquema existente, así que el primer cambio del modelo obliga a borrar la base.
  - Correr `dotnet ef database update` como step del pipeline: necesita que el agente de GitHub llegue a Azure SQL (abrir el firewall a sus IPs) y tener la connection string en el job.
- **Por qué:** las bases de QA y PROD de Azure se crean vacías. Con `Migrate()` al arrancar, cada App Service deja su base con las tablas en el primer deploy, sin pasos manuales, y un cambio futuro del modelo se aplica con una migración nueva sin perder datos. La tabla `__EFMigrationsHistory` registra qué migraciones ya se aplicaron, así que correrlo en cada arranque es seguro.
- **Cómo se crea una migración:** `dotnet-ef` está como herramienta local del repo (`dotnet-tools.json`):
  `dotnet tool restore` y después `dotnet ef migrations add <Nombre> --project BibliotecaApi`.
  Como `Program.cs` exige la connection string, para generar migraciones hay que definir una cualquiera (no se conecta).
- **Límite:** si se escalara a varias instancias, todas intentarían migrar a la vez. Con una sola instancia por ambiente no pasa.

### 8. `EnableRetryOnFailure`
- **Decisión:** EF reintenta errores transitorios de conexión.
- **Por qué:** Azure SQL y un SQL Server en contenedor recién levantado pueden rechazar las primeras conexiones. Es una sola línea.

### 9. CORS con orígenes por variable de entorno
- **Decisión:** la API solo acepta llamadas del navegador desde los orígenes listados en `CorsAllowedOrigins` (separados por coma).
  - Local: `appsettings.json` trae `http://localhost:4200,http://localhost:8080` (`ng serve` y el front de compose).
  - Azure: el App Service de la API de QA tiene la URL del front de QA y el de PROD la del front de PROD (fase 5). Una variable de entorno pisa el valor de `appsettings.json`.
- **Alternativas:** `AllowAnyOrigin()` (era lo que tenía al principio), o URLs fijas en el código.
- **Por qué:** front y API están en App Services distintos (dominios distintos), así que sin CORS el navegador bloquea las llamadas. Abrirlo a cualquier origen deja que cualquier página use la API desde el navegador de un usuario. Las URLs dependen del ambiente, así que van en configuración y no en el código (es la misma imagen en QA y PROD).
- Si la variable está vacía no se permite ningún origen: falla cerrado. Al arrancar, la API loguea los orígenes habilitados para poder diagnosticarlo.
- **Verificado:** con `Origin: http://localhost:8080` la API responde `Access-Control-Allow-Origin`. Con otro origen no lo manda y el navegador bloquea la llamada.

### 9b. Swagger siempre activo
- **Por qué:** sirve para probar QA y mostrar la API en la defensa. En un sistema real lo apagaría en PROD.

### 10. .NET 8 / EF Core 8 y `.sln` clásico
- **Decisión:** `net8.0` y paquetes EF Core 8.0.x. La solución es `Biblioteca.sln` (no `.slnx`).
- **Por qué:** .NET 8 es LTS y es lo que pide la consigna. EF Core 9/10 no soportan net8. El SDK 10 crea `.slnx` por defecto, pero el SDK 8 no lo entiende, así que forcé el formato clásico.

---

## Fase 2: Frontend Angular + tests Jasmine

### 11. Angular 22 con Karma (no Vitest)
- **Decisión:** proyecto creado con `ng new --test-runner=karma`. Es standalone y zoneless (lo que trae por defecto Angular 22).
- **Alternativas:** Vitest, que es el runner por defecto desde Angular 21 (Karma figura como *deprecated* para proyectos nuevos).
- **Por qué:** la consigna pide Jasmine + Karma + karma-junit-reporter, y es lo que ya usé en los TPs y en el pipeline viejo. Karma sigue soportado por el builder `@angular/build:unit-test`.
- **Qué cambié respecto a los TPs:** el flag `--code-coverage` del pipeline viejo no existe en el builder nuevo, ahora es `--coverage`. Lo dejé en un script `npm run test:ci` para que el pipeline y la máquina local corran exactamente lo mismo.

### 12. Una sola pantalla, un componente
- **Decisión:** `App` muestra libros (listar/crear) y préstamos (prestar/devolver). Sin router.
- **Alternativas:** un componente por sección, con rutas.
- **Por qué:** prestar o devolver cambia el stock que se ve en la tabla de libros. Con un solo componente basta con "recargar las dos listas" y no hace falta comunicar componentes ni compartir estado. Para 4 acciones, separar sería sobreingeniería.

### 13. Las reglas de negocio NO se repiten en el front
- **Decisión:** el front no chequea stock ni la cantidad de préstamos. Llama a la API y muestra el `mensaje` que devuelve el 400.
- **Por qué:** si la regla estuviera en los dos lados podrían quedar distintas. La API es la única fuente de verdad (y ya está testeada).

### 14. `BibliotecaService` como único punto de acceso HTTP
- **Decisión:** el componente no conoce URLs ni `HttpClient`.
- **Por qué:** es el mismo criterio que en el back. En los tests del componente el servicio se reemplaza por un `jasmine.createSpyObj` (el "Moq" de Jasmine), y el servicio se testea aparte con `HttpTestingController` (verifica URL, método y body sin hacer requests reales).

### 15. URL de la API configurable en runtime: mismo mecanismo que el TP08
- **Decisión:** uso el mecanismo del TP08 (repo de la cátedra `CrudAngularConEnvironment`):
  1. `src/generate-env.js` corre antes de `npm start` y `npm run build`. Escribe `assets/env.js` con `window['env'] = { apiUrl: '...' }`, tomando la variable de entorno `API_URL` o `http://localhost:5000` por defecto.
  2. `index.html` carga `assets/env.js` **antes** que Angular.
  3. `src/environments/environment.ts` lee `window.env.apiUrl` (o usa el default si no está, como en Karma).
  4. `BibliotecaService` usa `environment.apiUrl`.
  5. `src/typing.d.ts` le declara a TypeScript que `window` tiene `env`.
  6. En el contenedor, nginx **reescribe** `assets/env.js` al arrancar con el `API_URL` del App Service (decisión 21).
- **Diferencias con el TP08:**
  - Angular 22 ya no tiene `src/assets`: los estáticos van en `public/`, así que se genera `public/assets/env.js`. Se sigue sirviendo en la misma URL `assets/env.js`.
  - Hay un solo `environment.ts` (en el TP había `environment.ts` y `environment.prod.ts` idénticos). Con uno alcanza, porque el valor no depende del build.
  - `apiUrl` es la URL **base** de la API (`https://...azurewebsites.net`), sin `/api/Employee`, porque hay dos controllers (`/api/libros` y `/api/prestamos`).
  - `public/assets/env.js` está en `.gitignore` porque es un archivo generado.
- **Alternativas:** compilar una imagen por ambiente con `fileReplacements` de Angular.
- **Por qué:** quiero **una sola imagen** que pase por QA y, si los tests de integración dan bien, llegue **idéntica** a PROD. Si la URL quedara compilada adentro, la imagen de PROD sería otra imagen y no la que se probó. Además, es el mecanismo que ya expliqué en el TP08.

### 16. Signals para el estado
- **Por qué:** en una app zoneless Angular redibuja cuando cambia un signal. Por eso las listas y el mensaje de error que llegan por HTTP son signals. Los campos de los formularios son propiedades comunes con `ngModel`.

### 17. Atributos `data-cy`
- **Decisión:** los elementos que se testean tienen `data-cy="..."`. Los uso en los tests de Karma y los voy a usar en Cypress.
- **Por qué:** los selectores no se rompen si cambio estilos, clases o textos.

### 18. Reportes de Karma
- JUnit → `test-results/test-results.xml` (mismo path que el pipeline viejo, para dorny/test-reporter).
- Cobertura → `coverage/lcov.info` + reporte HTML en `coverage/lcov-report/` (se sube como artefacto).
- `ChromeHeadless` por defecto: el agente de CI no tiene pantalla. Localmente no tengo Chrome, uso Edge (que también es Chromium) con la variable `CHROME_BIN`.

---

## Fase 3: Dockerfiles + docker-compose

### 19. Las imágenes se construyen desde los artefactos (no multi-stage)
- **Decisión:** `docker/api/dockerfile` y `docker/front/dockerfile` **no compilan**: solo copian la salida de `dotnet publish` (drop-back) y de `ng build` (drop-front).
- **Alternativas:** Dockerfile multi-stage, que compila adentro (`FROM sdk AS build` … `FROM aspnet`).
- **Por qué:** es la estructura del pipeline de los TPs y tiene una ventaja concreta: lo que entra en la imagen son **los mismos binarios que pasaron los tests unitarios** en el job de build. Con multi-stage se compilaría dos veces y la imagen tendría un binario que nadie testeó.
- **Costo:** para levantar local hay que generar los artefactos antes del `docker compose up`. Lo resuelve `levantar.ps1` (decisión 22).

### 20. Imagen de la API: runtime 8.0, puerto 8080, usuario sin privilegios
- `mcr.microsoft.com/dotnet/aspnet:8.0`: solo runtime, sin SDK, así que la imagen es más chica.
- Escucha en **8080** (el default de .NET 8) y corre con el usuario `app` (no root). En App Service hay que indicarlo con el setting `WEBSITES_PORT=8080` (fase 5).
- La connection string llega por variable de entorno, nunca está en la imagen.
- **Qué cambié respecto a los TPs:** antes se usaba el puerto 80 corriendo como root.

### 21. Imagen del front: nginx + script que reescribe `assets/env.js` al arrancar
- **Decisión:** `nginx:alpine` sirve los estáticos. Un script en `/docker-entrypoint.d/` (la imagen oficial de nginx ejecuta lo que haya ahí antes de arrancar) reescribe `assets/env.js` con la variable `API_URL`, con el mismo formato que genera `generate-env.js`: `window['env'] = { apiUrl: '...' }`.
- **Verificado:** con la misma imagen y `-e API_URL=https://biblioteca-api-qa.azurewebsites.net`, el contenedor sirve esa URL en `assets/env.js`.
- **Alternativas:** usar `envsubst` sobre todo el bundle, o compilar una imagen por ambiente.
- **Por qué:** una sola imagen para QA y PROD (ver decisión 15). El script y la config de nginx están **inline en el Dockerfile** (heredoc `<<EOF`) porque el contexto de build es la carpeta del artefacto, y ahí no hay otros archivos del repo.
- `env.js` se sirve con `Cache-Control: no-store`, así que un cambio de `API_URL` se ve sin que el navegador use la versión vieja.

### 22. docker-compose para desarrollo local, con un solo comando (`.\levantar.ps1`)
- **Decisión:** 3 servicios (`db` con SQL Server 2022, `api`, `front`) usando **los mismos Dockerfiles** que el pipeline.
- **Un comando:** `.\levantar.ps1` hace lo mismo que los jobs de build: `dotnet publish` (artifacts/drop-back), `npm run build` (dist/.../browser) y `docker compose up -d --build --wait`. Si no existe `.env`, genera uno con una contraseña aleatoria. Corta si cualquier paso falla (mira `$LASTEXITCODE`, porque docker y npm escriben su progreso en stderr aunque todo salga bien).
- **Alternativa descartada:** Dockerfiles multi-stage solo para local. Habría dos formas distintas de construir las imágenes, y lo que pruebo local no sería lo mismo que construye el pipeline.
- La API de compose tiene `CorsAllowedOrigins=http://localhost:8080`.
- `db` tiene un healthcheck (`sqlcmd SELECT 1`) y `api` espera con `depends_on: condition: service_healthy`, porque SQL Server tarda unos 20 s en aceptar conexiones.
- La contraseña de `sa` está en `.env`, que no se versiona. Se versiona `.env.example`. Si falta, compose falla con un mensaje claro (`${VAR:?mensaje}`).
- Puertos: API en `localhost:5000`, front en `localhost:8080`. El front tiene `API_URL=http://localhost:5000` y no `http://api:8080`, porque quien llama a la API es **el navegador** (en el host) y no el contenedor de nginx.
- SQL Server sin volumen: `docker compose down` borra los datos. Para desarrollo y para Cypress está bien empezar siempre de cero.

### 23. Bug encontrado al probar contra el stack real
- `PrestamoRequest` era un `record` posicional con `[Required]` en las propiedades. ASP.NET lo rechaza en runtime (500 en **cada** POST a `/api/prestamos`).
- Los tests unitarios del controller no lo detectaron porque llaman al método directo, sin pasar por el model binding de MVC. **Esto justifica los tests de integración** (fase 4): hay errores que solo aparecen con la app real levantada.
- Lo pasé a una clase común.

---

## Fase 4: Tests de integración con Cypress

### 24. Qué prueban y por qué Cypress
- **Decisión:** 5 tests E2E (`BibliotecaAngular/cypress/e2e/biblioteca.cy.ts`) que manejan la pantalla real: navegador → nginx → API → SQL Server. Uno por comportamiento: crear libro, prestar (baja stock + devolución a 14 días), sin stock, máximo 3 activos, devolver (sube stock).
- **Alternativas:** tests de integración solo de la API (`WebApplicationFactory` + `HttpClient`).
- **Por qué:** los unitarios ya prueban cada regla aislada. Lo que falta probar es que **las piezas desplegadas funcionen juntas**: que el front encuentre la API (API_URL), que CORS deje pasar, que la base tenga las tablas (migraciones) y que el model binding acepte el JSON. El bug de la decisión 23 es justo de ese tipo. Cypress es lo que usé en los TPs.

### 25. Cada test crea sus propios datos
- **Decisión:** los tests crean sus libros y socios desde la UI, con un sufijo único (`Libro-<timestamp>`). No hay datos semilla ni limpieza.
- **Alternativas:** cargar datos de prueba fijos (seed) o limpiar la base antes de cada corrida.
- **Por qué:** en el pipeline corren contra la base de **QA**, que no se borra entre corridas. Con nombres únicos, cada corrida es independiente de las anteriores y los tests no se pisan entre sí (por ejemplo, la regla de "3 activos" usa un socio nuevo cada vez). Lo verifiqué corriendo la suite dos veces seguidas sobre la misma base. Los tests tampoco dependen del orden en que se ejecutan.
- **Costo:** la base de QA acumula datos de prueba. Para QA es aceptable, y PROD tiene su propia base (nunca se le corren tests).

### 26. `baseUrl` por parámetro
- **Decisión:** por defecto `http://localhost:8080` (el front de compose). Se cambia con `--config baseUrl=...` o con `--env baseUrl=...`. Esta última es la forma del pipeline del TP08: el `setupNodeEvents` la copia a `config.baseUrl`.
- **Por qué:** es la misma suite para local y para QA. Solo hace falta la URL del **front**: la del API la resuelve el propio front con su `assets/env.js`, así que de paso se prueba que esa configuración esté bien.

### 27. Config de Cypress
- Reporter **JUnit** → `cypress/results/results-[hash].xml` (un archivo por spec), igual que en el TP08, para dorny/test-reporter.
- `retries: { runMode: 1 }`: en CI reintenta una vez un test que falla, por fallas de red puntuales contra Azure. Si falla dos veces, falla. En modo interactivo no reintenta, así no se esconden errores mientras desarrollo.
- Timeouts más largos (`defaultCommandTimeout` 15 s, `pageLoadTimeout` 120 s) por el *cold start* de App Service.
- `video: false` y `supportFile: false`: los helpers (`crearLibro`, `prestar`, ...) están en el mismo spec, a la vista.
- Navegador: Cypress avisa que Electron (el default) está deprecado. En el pipeline uso `--browser chrome` (ubuntu-latest trae Chrome) y local `--browser edge`.
- **Qué cambié respecto a los TPs:** el pipeline viejo instalaba Cypress y TypeScript con `npm install` dentro del step y corría con `continueOnError: true`. Ahora Cypress está en `devDependencies` (se instala con `npm ci`) y **un test de integración que falla frena el deploy a PROD**.
- npm 11 ya no ejecuta los scripts de instalación de los paquetes por defecto, así que el binario de Cypress se baja con `npx cypress install`. Hay que tenerlo en cuenta en el pipeline.

---

## Fase 5: Pipeline de GitHub Actions (`.github/workflows/ci-cd.yml`)

### 28. Misma estructura que el pipeline de Azure DevOps
- **Decisión:** los jobs se llaman igual que mis stages/jobs de ADO: `BuildDotnet`, `BuildAngular`, `DockerBuildAndPush`, `DeployImagesToAppServiceQA`, `IntegrationTests`, `DeployImagesToAppServicePROD`. Se encadenan con `needs` (equivalente a `dependsOn`). Las variables usan los mismos nombres en el bloque `env:` y cada step tiene un comentario `# ADO: <tarea equivalente>`.
- **Grafo:** `BuildDotnet` y `BuildAngular` corren en paralelo → `DockerBuildAndPush` → `DeployImagesToAppServiceQA` → `IntegrationTests` → `DeployImagesToAppServicePROD`.
- Todos los jobs corren en `ubuntu-latest`. En el TP `BuildDotnet` corría en Windows; Linux es más rápido y es el mismo SO de los contenedores.
- Variables que saqué: las de ACI (`container-cpu-*`, `*ContainerInstanceName*`), porque el deploy es solo a App Service, y `configuration`, que estaba duplicada con `buildConfiguration`.

### 29. Disparadores: PR = validar, push a main = desplegar
- **Decisión:** `pull_request` a main corre **solo** `BuildDotnet` y `BuildAngular` (build + tests unitarios). `push` a main (el merge del PR) corre todo. Se logra con `if: github.event_name == 'push'` en `DockerBuildAndPush`. Como los jobs siguientes dependen de él, también se saltean.
- **Por qué:** el código de un PR todavía no está aprobado, así que no tiene sentido publicar imágenes ni tocar QA con él. El PR solo tiene que demostrar que compila y que los tests pasan: esos son los checks obligatorios de la protección de rama (decisión 33).
- **Qué cambié respecto a los TPs:** antes `trigger: main` corría todo en cada push y no había validación previa.

### 29b. Deploy activable con una variable (`AZURE_DEPLOY_ENABLED`)
- **Decisión:** `DockerBuildAndPush` corre solo si es un push a main **y** la variable de repositorio `AZURE_DEPLOY_ENABLED` vale `true`. Sin la variable, el job y todos los que dependen de él (QA, Cypress, PROD) quedan *skipped*, y la corrida de `main` queda en verde con build + tests unitarios.
- **Qué pasó:** el primer merge (PR #1) disparó el pipeline completo. Los builds pasaron, pero `DockerBuildAndPush` falló en "Iniciar sesión en Azure" porque no hay `AZURE_CREDENTIALS`. Los recursos de Azure no existen por la cuota de App Service (decisión 40), así que cada push a main iba a quedar en rojo.
- **Alternativas:**
  - Dejarlo fallar. Es honesto, pero `main` en rojo esconde los fallos reales (un test roto se ve igual que "no hay Azure").
  - Comentar o borrar los jobs de deploy, lo que obliga a reescribir el YAML para volver.
  - Condicionar por la existencia del secret: GitHub no deja usar `secrets` en un `if` de job.
- **Por qué una variable y no un secret:** no es información sensible, es un interruptor. Las variables (`vars.X`) sí se pueden usar en el `if` de un job y se ven en Settings.
- **Cómo se vuelve al pipeline completo:** Settings → Secrets and variables → Actions → **Variables** → `AZURE_DEPLOY_ENABLED = true` (después de crear los recursos y los secrets). No se toca el YAML.

### 30. Tag de imagen = `github.sha`
- **Decisión:** `imageTag: ${{ github.sha }}` en lugar de `latest`.
- **Por qué:**
  - Se sabe exactamente qué commit corre en cada ambiente.
  - PROD recibe **la misma imagen** que pasó QA (mismo tag; no se reconstruye).
  - Volver atrás es redesplegar un tag anterior.
  - Con `latest`, un push nuevo podía cambiar lo que iba a PROD entre la aprobación y el deploy.
- **Qué cambié respecto a los TPs:** `frontImageTag`/`backImageTag: 'latest'`.

### 31. Tests: sin `continueOnError` y con reportes
- **Decisión:** ningún step de tests tiene `continue-on-error`. Si falla un test unitario, falla su job y no se construyen imágenes. Si falla Cypress, no se despliega a PROD.
- Los reportes se publican con `dorny/test-reporter` (equivalente a `PublishTestResults@2`) con `if: success() || failure()`. Así se publican también cuando los tests fallan, para ver **cuál** falló, sin cambiar el resultado del job. Lee el `.trx` de xUnit (`--logger trx`) y los JUnit de Karma y Cypress. Necesita el permiso `checks: write`.
  - **Dónde se ven:** en el **resumen de cada job** (pestaña *Summary* de la corrida: "BuildDotnet summary", "BuildAngular summary"), no como un check separado en el PR. Al principio esperaba un check y no aparecía; dorny v2 y v3 tienen `use-actions-summary: true` por defecto. En ADO, `PublishTestResults@2` los mostraba en la pestaña *Tests* de la corrida, que es el equivalente.

### 31b. Versiones de las actions (Node 24)
- La primera corrida en GitHub tiró el aviso *"Node.js 20 is deprecated"* para `checkout@v4`, `setup-dotnet@v4`, `setup-node@v4`, `upload-artifact@v4` y `dorny/test-reporter@v2`. Las subí a las versiones vigentes, que corren en Node 24: `checkout@v7`, `setup-dotnet@v6`, `setup-node@v7`, `upload-artifact@v7`, `download-artifact@v8`, `dorny/test-reporter@v3` y `azure/login@v3`.
- Antes de subirlas revisé las notas de cada versión mayor. Los cambios incompatibles son por el runtime (que los runners de GitHub ya cumplen) o no me afectan: `download-artifact@v5` cambia las descargas **por ID**, y yo descargo **por nombre**. También verifiqué que `azure/login@v3` siga aceptando `creds` y que dorny v3 siga soportando `dotnet-trx` y `java-junit`.
- **Limitación:** `download-artifact` y `azure/login` solo corren en los jobs de deploy, que hoy están salteados (decisión 29b). Se van a probar de verdad cuando se active `AZURE_DEPLOY_ENABLED`.
- La cobertura se sube como artefacto (`coverage-back` en formato Cobertura, `coverage-front` con lcov y HTML).
- **Cobertura del back sin migraciones:** al agregar las migraciones de EF Core (decisión 7), la cobertura bajó de ~60 % a ~26 %, porque se contaba código **generado** por `dotnet ef`. `coverage.runsettings` excluye el namespace `BibliotecaApi.Migrations` y la cobertura vuelve a ~59 %. Medir código generado no dice nada de cuánto de mi lógica está testeada.
- **Qué cambié respecto a los TPs:** el front y Cypress tenían `continueOnError: true`, así que un test roto llegaba igual a producción.

### 32. Imágenes desde los artefactos (igual que en ADO)
- `BuildDotnet` publica `drop-back` y `BuildAngular` publica `drop-front` (`upload-artifact`). `DockerBuildAndPush` los descarga y usa cada uno como contexto del `docker build`. Los Dockerfiles los toma del checkout del repo (en ADO los publicaba como artefactos aparte; acá alcanza con el checkout).
- `dotnet publish` sin zip: `upload-artifact` ya comprime y descomprime solo. Así me ahorro el `ExtractFiles@1` que en el TP08 hizo falta porque no encontraba la carpeta `api`.
- Los comandos de Docker son `docker build`/`docker push` directos, no una action: son los mismos que corro local y se leen sin conocer la action.

### 33. Protección de `main` con 0 aprobaciones (trabajo solo)
- **Decisión:** una regla de protección en `main` que exige PR y los checks `BuildDotnet` y `BuildAngular` en verde, con **0 aprobaciones requeridas**.
- **Alternativas:** exigir 1 aprobación. No sirve trabajando solo: GitHub no deja aprobar tu propio PR, así que nunca podría mergear (o tendría que usar "bypass" de admin, que anula la regla).
- **Por qué:** la protección igual garantiza que **nada entra a main sin pasar build + tests unitarios**, y que no se pueden hacer pushes directos. La aprobación humana real está donde más importa: el environment `production` tiene **required reviewers** y el deploy a PROD queda en pausa hasta que lo apruebo.

### 34. PROD: depende de Cypress, con aprobación manual y su propia base
- `DeployImagesToAppServicePROD` tiene `needs: IntegrationTests` (antes dependía solo del deploy a QA) y `environment: production`, con required reviewers (se configura en GitHub, ver fase 6).
- `CNN_STRING_PROD` conviene cargarlo como **secret del environment `production`**, no del repo: GitHub solo lo entrega a jobs de ese environment, y recién **después** de la aprobación.
- QA y PROD usan bases distintas (`CNN_STRING_QA` / `CNN_STRING_PROD`). Cypress solo corre contra QA, porque crearía datos de prueba en la base real. En PROD solo se verifica que levantó la versión correcta.
- **Qué cambié respecto a los TPs:** `WebAppApiNameContainersPROD` valía `'gr-crud-front-prod'`, el mismo nombre que el front, así que en PROD la API y el front se pisaban. Además el `echo` de la connection string la mostraba en el log.

### 35. Esperar a que App Service corra la versión nueva antes de testear
- **Problema:** `az webapp config container set` termina **antes** de que App Service baje la imagen y reinicie el contenedor. Si Cypress arrancara en ese momento, podría testear la **versión vieja** y dar un verde falso que habilite PROD.
- **Decisión:** el pipeline pone `APP_VERSION=<sha>` como app setting. La API lo devuelve en `GET /api/version` y nginx lo escribe en `assets/env.js` (`version: '<sha>'`). Un step consulta cada 10 s (hasta 10 min) y recién sigue cuando **los dos** responden con el commit nuevo. En PROD se hace lo mismo como smoke test final.
- **Alternativas:** un `sleep` fijo (puede ser poco o demasiado), o mirar si responde HTTP 200 (lo responde también la versión vieja).
- **Costo:** un endpoint de 2 líneas y un campo más en `env.js`. El mecanismo del TP08 queda igual: el campo `version` la app no lo usa.

### 35b. Tests de integración en el pipeline sin Azure (`IntegrationTestsLocal`)
- **Problema:** sin recursos de Azure (decisión 40), el deploy está desactivado (decisión 29b). Así, el pipeline nunca corría los tests de integración: Cypress solo estaba pensado contra QA.
- **Decisión:** un job `IntegrationTestsLocal` que, en un push a main y **solo mientras `AZURE_DEPLOY_ENABLED` no sea `true`**, levanta dentro del runner de GitHub el mismo stack que uso en local y corre Cypress contra él:
  1. Descarga `drop-back` y `drop-front` a las mismas rutas que usa `docker-compose.yml`.
  2. `docker compose up -d --build --wait`: SQL Server + API + front, con **los mismos Dockerfiles** del deploy.
  3. `npx cypress run` contra `http://localhost:8080` y reporte en el Summary (dorny).
  4. Si falla, sube las capturas de Cypress y muestra los logs de los contenedores.
- **El secreto:** la contraseña de SQL Server es el GitHub Secret **`MSSQL_SA_PASSWORD`**. El job la pasa como variable de entorno y `docker compose` la toma de ahí (en mi PC la toma de `.env`, que no se versiona). No está en ningún archivo del repo, y si apareciera en el log, GitHub la enmascara (`***`). Si el secret falta, el job falla con un mensaje claro.
- **Verificado en local:** simulé el job pasando la contraseña **solo** por variable de entorno (con `--env-file` vacío, para que no use `.env`). SQL quedó sano, la API se conectó y Cypress dio 5/5.
- **Alternativas:**
  - Correr el workflow en mi PC con `act`: es otra herramienta, y no se parece del todo al runner real.
  - `services:` de GitHub Actions para SQL Server, con la API y el front levantados en el runner sin Docker: es otra forma de levantar todo distinta a la de local, así que lo que pruebo no sería lo mismo.
  - No correr integración en el pipeline: el pipeline quedaría sin la mitad de los tests.
- **Por qué:** con docker-compose, el pipeline prueba **exactamente** lo que corro en local (mismas imágenes, mismo compose), es gratis (repo público, runner descartable) y deja el pipeline completo: build → tests unitarios → imágenes → stack → tests de integración.
- **Qué no cambia:** los PR siguen corriendo solo build + tests unitarios (decisión 29). Si se activa Azure, este job se saltea y vuelve el camino original (QA → `IntegrationTests` → aprobación → PROD).
- **Diferencia con CLAUDE.md:** es un job que no estaba en mi pipeline de ADO. Lo agrego como adaptación porque no hay Azure, no como reemplazo.

### 36. Despliegue: el pipeline actualiza, no crea
- **Decisión:** los App Services, el plan, el ACR y las bases se crean **una vez** con los comandos `az` de la fase 6. El pipeline solo cambia la imagen (`az webapp config container set`) y los app settings (`az webapp config appsettings set`).
- **Alternativas:** el "si no existe, crealo" del pipeline viejo (`az webapp create ... nginx`).
- **Por qué:** el pipeline no necesita permisos para crear recursos, y la infraestructura no cambia según el resultado de un `if` en bash (en el TP ese `if` estaba mal escrito para el front y nunca detectaba que el App Service ya existía).

### 37. ACR sin contraseñas: identidad administrada
- **Decisión:** cada App Service tiene una identidad administrada con el rol `AcrPull` sobre el ACR y `acrUseManagedIdentityCreds=true` (fase 6). El pipeline no maneja credenciales de ACR.
- **Alternativas:** usuario admin del ACR, como en el TP (`az acr credential show` y `--container-registry-password`).
- **Por qué:** con el usuario admin, la contraseña del registro queda guardada en la configuración de cada App Service y pasa por el pipeline. Con identidad administrada no existe ninguna contraseña que filtrar o rotar. El único secreto de Azure es `AZURE_CREDENTIALS` (el service principal del pipeline).

### 38. Otros detalles
- `concurrency`: dos pushes seguidos a main no despliegan QA a la vez; el segundo espera. En PRs, un commit nuevo cancela la corrida anterior.
- `permissions` mínimos: `contents: read` + `checks: write`.
- `--output none` en los `az ... appsettings set`: sin esto, az imprime todos los settings, incluida la connection string. GitHub igual enmascara los secrets en el log, pero mejor no depender de eso.
- `CYPRESS_INSTALL_BINARY=0` en `BuildAngular`: Cypress está en devDependencies, pero ese job no lo usa (son unos 500 MB menos para bajar).
- Environment `qa` sin protección: solo sirve para que GitHub muestre qué commit está en QA y el link.

---

## Fase 6: Recursos de Azure y configuración de GitHub

Archivos: `infra/crear-recursos-azure.ps1` (comandos `az`, los corro yo una vez) e `infra/configurar-github.md` (secrets, environments y protección de rama).

### 39. Infraestructura con un script de az CLI, corrido a mano una vez
- **Decisión:** un script de PowerShell comentado, con bloques numerados, que crea todo. No lo corre el pipeline.
- **Alternativas:** crear los recursos a mano desde el Portal (como en los TPs), o Infrastructure as Code (Bicep/Terraform).
- **Por qué:** el Portal no deja registro de qué se configuró ni se puede repetir. Bicep/Terraform es lo correcto en un proyecto real, pero agrega un lenguaje más que no es el foco del TP. Un script de `az` es repetible, se lee de arriba abajo y usa los mismos comandos que el pipeline.
- Los nombres del script coinciden con el `env:` de `ci-cd.yml` (lo verifiqué). Al principio el script comprueba que los nombres globales estén libres (ACR, `*.azurewebsites.net`, `*.database.windows.net`).
- **Registro de proveedores:** una suscripción nueva tiene que registrar cada proveedor de recursos (`Microsoft.ContainerRegistry`, `Microsoft.Web`, `Microsoft.Sql`) antes de crear su primer recurso. El Portal lo hace solo; `az` falla con `MissingSubscriptionRegistration`. Me pasó en la primera corrida, así que el script ahora los registra con `az provider register --wait` (si ya están registrados, no hace nada).
- **Ejecutar el script en Windows:** la política de ejecución de PowerShell bloquea los `.ps1` por defecto. Para correrlo en una sola terminal: `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` (no cambia nada del sistema).

### 40. Un plan B1 compartido por los 4 App Services (y la historia de la cuota)
- **Decisión:** un solo plan Linux **B1** (~USD 13/mes, con Always On) para API y front de QA y PROD.
- **Cómo llegué acá:**
  1. La primera corrida falló con *"Current Limit (B1 App Service instances): 0"* en `brazilsouth` y en `eastus2`. La suscripción era una **prueba gratuita** (`FreeTrial_2014-09-01`, 200 US$ de crédito, límite de gasto activado), que arranca con cuota 0 de App Service y no permite pedir aumentos.
  2. Probé F1 (gratis): también estaba en 0.
  3. **Actualicé la suscripción a pago por uso** (`PayAsYouGo`). Se conserva el crédito, pero se desactiva el límite de gasto, así que lo que supere el crédito se cobra a la tarjeta. Con eso, B1 pasó a tener cuota 30 en `eastus2`; F1 siguió en 0 (Azure maneja el tier gratuito aparte).
- **Alternativas:**
  - F1, si hubiera cuota: es gratis, pero no tiene Always On (cold starts de ~30 s) y limita la CPU a 60 min/día.
  - Usar otra suscripción (Azure for Students).
  - Un plan por ambiente, que sería lo correcto en producción (si QA consume toda la CPU, no afecta a PROD), pero duplica el costo.
- **Por qué B1:** es el único SKU con cuota disponible. Además, Always On evita cold starts durante los tests de Cypress y la defensa. El costo sale del crédito (ver decisión 45).
- **Always On** activado: el contenedor no se descarga por inactividad.
- **Región:** el script separa `$location` (grupo de recursos y ACR, ya creados en `brazilsouth`) de `$appLocation` (plan, App Services y SQL, `eastus2`).
  - Que el ACR esté en otra región no molesta: los App Services bajan la imagen una vez por deploy.
  - SQL va en la misma región que los App Services, porque cada consulta de la API sí cruza la red.
- Un plan por ambiente sería lo correcto en producción (si QA consume toda la CPU, no afecta a PROD). Para el TP no aporta.

### 41. Azure SQL: un servidor, dos bases Basic
- **Decisión:** un servidor lógico `gaspar-biblioteca-sql` con dos bases separadas, `biblioteca-qa` y `biblioteca-prod` (Basic, 5 DTU, ~USD 5/mes c/u).
- **Alternativas:** serverless con oferta gratuita (se pausa sola y la primera conexión tarda), o dos servidores.
- **Por qué:** bases separadas cumplen la consigna (los datos de prueba de Cypress nunca tocan PROD) y Basic tiene rendimiento predecible. Dos servidores no suman aislamiento real para este caso.
- **Firewall:** solo la regla especial `0.0.0.0` ("permitir servicios de Azure"), para que entren los App Services. No queda abierta a internet. Para entrar desde mi PC se agrega mi IP aparte.
- **Contraseña:** el script la genera al azar, no la escribe en ningún archivo y la copia directo al portapapeles para pegarla en GitHub Secrets.
- **Limitación conocida:** QA y PROD usan el mismo usuario admin. Lo correcto sería un usuario de base por ambiente con permisos mínimos. Lo dejo anotado como mejora.
- Las tablas no se crean a mano: las crea la API con `Database.Migrate()` en el primer arranque (decisión 7).

### 42. Service principal con permisos mínimos
- **Decisión:** `gh-biblioteca-cicd` con rol **Contributor sobre el grupo de recursos** (no sobre la suscripción). Su JSON (`--json-auth`) es el secret `AZURE_CREDENTIALS`.
- **Alternativas:**
  - Contributor sobre toda la suscripción, que es lo que suele hacer una Service Connection de ADO por defecto.
  - OIDC (federated credentials), donde no hay ningún secreto guardado: GitHub pide un token temporal en cada corrida.
- **Por qué:** si se filtrara el secret, el daño queda limitado a este grupo de recursos. OIDC es mejor todavía y sería el siguiente paso, pero la consigna fija `AZURE_CREDENTIALS` y así el login es igual de simple de explicar. `az` avisa que `--json-auth` está deprecado, pero sigue funcionando con `azure/login`.
- **Qué cambié respecto a los TPs:** la Service Connection de ADO (`ServiceConnectionARM`) pasa a ser un secret de GitHub.

### 43. ACR sin usuario admin
- El ACR se crea con `--admin-enabled false`. Cada App Service se crea con identidad administrada + rol `AcrPull` sobre el ACR (`--assign-identity [system] --role AcrPull --scope <acr>`) y `--acr-use-identity true`. Ver decisión 37.

### 44. GitHub: dónde va cada secret y cada aprobación
- `AZURE_CREDENTIALS` y `CNN_STRING_QA`: secrets del **repositorio**.
- `CNN_STRING_PROD`: secret del **environment `production`**, que solo se entrega al job de PROD y después de aprobarlo.
- Environment `production`: required reviewer = yo, **"Prevent self-review" destildado** (trabajo solo) y deploy solo desde `main`.
- Ruleset de `main`: PR obligatorio con 0 aprobaciones, checks `BuildDotnet` y `BuildAngular` obligatorios, sin force push y sin bypass (ver decisión 33).
- **Orden de la primera vez:** Azure → secrets/environments → PR (corren los checks) → recién ahí se pueden marcar como obligatorios → merge.

### 45. Costo y limpieza
- Unos **USD 28/mes** en total (ACR Basic ~5 + plan B1 ~13 + 2 bases Basic ~5 c/u), o sea ~USD 0,93/día. Se descuenta primero de los 200 US$ de crédito, que vence el 29/12/2026.
- La suscripción es de **pago por uso, sin límite de gasto**: lo que exceda el crédito, o lo que quede prendido después del 29/12, se cobra a la tarjeta. Por eso:
  - Hay una **alerta de presupuesto** en Cost Management (avisa por mail, no frena el gasto).
  - **Todo se borra después de la defensa**, antes del 29/12.
- Todo está en un solo grupo de recursos, así que se borra con `az group delete --name GasparUCC-Integrador --yes`. El service principal se borra aparte (está en Entra ID, no en el grupo).

---

## Fase 7: Documentación y pendientes

### 46. README orientado a "cómo lo corro"
- **Decisión:** el `README.md` explica qué es la app, cómo levantarla con un comando, cómo correr cada nivel de tests (con los mismos comandos que el pipeline), cómo funciona el pipeline y cómo configurar Azure/GitHub. Cierra con una tabla de problemas comunes, armada con los errores que de verdad aparecieron: política de ejecución de PowerShell, falta de Chrome, runtime de .NET 8, proveedores no registrados y cuota de App Service.
- **Por qué:** el *por qué* de cada cosa está en este archivo; el README es para que otra persona (o yo en la defensa) lo pueda correr sin preguntar. No se repite el contenido: el README linkea acá.

### 47. Mejoras conocidas que dejé afuera (a propósito)
No las hice para mantener el alcance del TP, pero sé que existen y por qué convendrían:

| Mejora | Por qué convendría | Por qué no ahora |
|---|---|---|
| OIDC (federated credentials) en vez de `AZURE_CREDENTIALS` | No hay ningún secreto guardado; GitHub pide un token temporal en cada corrida. | La consigna fija `AZURE_CREDENTIALS`; agrega pasos en Entra ID. |
| Un usuario de SQL por ambiente con permisos mínimos | Hoy QA y PROD usan el admin del servidor. | Requiere crear usuarios con T-SQL dentro de cada base. |
| Un plan de App Service por ambiente | Si QA consume CPU, no afecta a PROD. | Duplica el costo. |
| Bicep/Terraform en vez de script `az` | Infraestructura declarativa, con detección de cambios. | Otro lenguaje más; el foco es CI/CD. |
| Restringir Swagger en PROD | Menos superficie expuesta. | Útil para la defensa. |
| Deployment slots (QA → PROD con *swap*) | Deploy sin corte y vuelta atrás instantánea. | Requiere plan Standard (S1) o superior. |
| `CorsAllowedOrigins` y las URLs derivadas de una sola variable por ambiente | Menos repetición entre QA y PROD en el workflow. | La repetición es explícita y se lee igual que en ADO. |

### Estado al cierre de la fase 7
- Todo probado en local: 18 tests de back, 12 de front y 5 de Cypress contra el stack de docker-compose. El pipeline replicado paso a paso con los mismos comandos.
- **Pendiente:** primera corrida real del pipeline en GitHub/Azure. El script de Azure usa B1 después de actualizar la suscripción a pago por uso (decisión 40).
