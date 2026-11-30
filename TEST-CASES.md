# Test cases: Biblioteca

**35 tests** en tres niveles. Todos siguen el patrón **AAA** (Arrange / Act / Assert) y se nombran `Metodo_Escenario_ResultadoEsperado`.

| Nivel | Herramientas | Cantidad | Dónde | Reporte en el pipeline |
|---|---|---|---|---|
| Unitarios back | xUnit + Moq + EF Core InMemory | 18 | `BibliotecaApi.Tests/` | Job `BuildDotnet` → Summary: *Tests unitarios back (xUnit)* + artefacto `coverage-back` |
| Unitarios front | Jasmine + Karma (ChromeHeadless) | 12 | `BibliotecaAngular/src/app/*.spec.ts` | Job `BuildAngular` → Summary: *Tests unitarios front (Karma)* + artefacto `coverage-front` |
| Integración | Cypress (navegador → nginx → API → SQL Server) | 5 | `BibliotecaAngular/cypress/e2e/biblioteca.cy.ts` | Job `IntegrationTestsLocal` → Summary: *Tests de integración (Cypress, docker-compose)* |

---

## Matriz de trazabilidad: regla de negocio → tests

| Regla | Unitario back | Unitario front | Integración |
|---|---|---|---|
| R1. No se presta un libro con stock 0 | UB-01 | UF-02 (muestra el error) | IT-03 |
| R2. Máximo 3 préstamos activos por socio | UB-02, UB-03 (límite), UB-15 (consulta) | UF-02 | IT-04 |
| R3. Devolución = préstamo + 14 días | UB-04 | – | IT-02 |
| R4a. Al prestar baja el stock | UB-05 | UF-03 (recarga) | IT-02, IT-03, IT-04 |
| R4b. Al devolver sube el stock | UB-08 | UF-05 | IT-05 |
| R5. No se devuelve dos veces | UB-09 | – | IT-05 (queda "Devuelto", sin botón) |
| Validaciones (socio vacío, inexistentes) | UB-06, UB-07a/b, UB-10 | UF-04, UF-07 | – |
| Errores HTTP (400 / 404) | UB-11, UB-12, UB-13 | UF-02, UF-07, UF-08 | IT-03, IT-04 |

---

## Unitarios back (18): `BibliotecaApi.Tests/`

### Servicio: reglas de negocio (`Services/PrestamoServiceTests.cs`)
Los repositorios se reemplazan con **Moq**: se prueba solo la lógica de `PrestamoService`, sin base de datos.

| ID | Test | Escenario (Arrange) | Resultado esperado (Assert) |
|---|---|---|---|
| UB-01 | `PrestarAsync_LibroSinStock_LanzaReglaNegocioException` | Libro con stock 0 | Lanza `ReglaNegocioException`. No crea el préstamo ni toca el stock. |
| UB-02 | `PrestarAsync_SocioConTresPrestamosActivos_LanzaReglaNegocioException` | Socio con 3 préstamos activos | Lanza `ReglaNegocioException`. No crea el préstamo. |
| UB-03 | `PrestarAsync_SocioConDosPrestamosActivos_CreaElPrestamo` | Caso límite: socio con 2 activos | Crea el préstamo (el 3.º está permitido). |
| UB-04 | `PrestarAsync_DatosValidos_FechaDevolucionEsCatorceDiasDespues` | Libro con stock, socio sin préstamos | `FechaDevolucion - FechaPrestamo` = 14 días exactos. |
| UB-05 | `PrestarAsync_DatosValidos_BajaElStockEnUno` | Libro con stock 2 | Stock queda en 1 y se guarda (`UpdateAsync` con stock 1). |
| UB-06 | `PrestarAsync_LibroInexistente_LanzaKeyNotFoundException` | El libro 99 no existe | Lanza `KeyNotFoundException` (→ 404). |
| UB-07a | `PrestarAsync_SocioVacio_LanzaReglaNegocioException("")` | Socio `""` | Lanza `ReglaNegocioException`. |
| UB-07b | `PrestarAsync_SocioVacio_LanzaReglaNegocioException("   ")` | Socio con solo espacios | Lanza `ReglaNegocioException`. |
| UB-08 | `DevolverAsync_PrestamoActivo_SubeElStockYMarcaDevuelto` | Préstamo activo de un libro con stock 0 | `Devuelto = true`, stock 1. Guarda libro y préstamo. |
| UB-09 | `DevolverAsync_PrestamoYaDevuelto_LanzaReglaNegocioExceptionYNoSumaStock` | Préstamo ya devuelto, stock 3 | Lanza `ReglaNegocioException`. El stock sigue en 3. |
| UB-10 | `DevolverAsync_PrestamoInexistente_LanzaKeyNotFoundException` | El préstamo 99 no existe | Lanza `KeyNotFoundException`. |

### Controller: traducción a HTTP (`Controllers/PrestamosControllerTests.cs`)
El servicio se mockea: se prueba que el controller devuelva el código correcto.

| ID | Test | Escenario | Resultado esperado |
|---|---|---|---|
| UB-11 | `Prestar_ServicioOk_DevuelveOk` | El servicio crea el préstamo | `200 OK` |
| UB-12 | `Prestar_ReglaDeNegocioRota_DevuelveBadRequest` | El servicio lanza `ReglaNegocioException` | `400 Bad Request` |
| UB-13 | `Devolver_PrestamoInexistente_DevuelveNotFound` | El servicio lanza `KeyNotFoundException` | `404 Not Found` |

### Repositorios: consultas reales (`Repositories/RepositoryTests.cs`)
Con **EF Core InMemory** (base nueva por test): se prueba que las consultas LINQ devuelvan lo correcto.

| ID | Test | Escenario | Resultado esperado |
|---|---|---|---|
| UB-14 | `LibroAddAsync_LibroNuevo_LoGuardaConId` | Libro nuevo | Se guarda con `Id > 0` y aparece al listar. |
| UB-15 | `CountActivosBySocioAsync_PrestamosMezclados_CuentaSoloLosActivosDelSocio` | "ana" con 2 activos + 1 devuelto; "beto" con 1 activo | Cuenta 2 (solo los activos de ana). |
| UB-16 | `LibroGetAllAsync_VariosLibros_LosDevuelveOrdenadosPorTitulo` | "Zama" y "Aleph" | Devuelve `["Aleph", "Zama"]`. |
| UB-17 | `PrestamoGetAllAsync_ConLibro_IncluyeElLibro` | Préstamo de "Rayuela", contexto limpio | El préstamo trae el libro con su título (`Include`). |

---

## Unitarios front (12): `BibliotecaAngular/src/app/`

### Componente (`app.spec.ts`)
`BibliotecaService` se reemplaza con un **espía de Jasmine** (el equivalente a Moq): no hay API real.

| ID | Test | Escenario | Resultado esperado |
|---|---|---|---|
| UF-01 | `ngOnInit_ApiDevuelveDatos_MuestraLibrosYPrestamos` | La API devuelve 1 libro y 1 préstamo | Se ven las filas y el stock. |
| UF-02 | `prestar_ApiRechazaPorReglaDeNegocio_MuestraElMensajeDeLaApi` | La API responde 400 `{ mensaje: "El libro no tiene stock." }` | Se muestra ese mensaje. |
| UF-03 | `prestar_ApiOk_RecargaLasListasYLimpiaElSocio` | Préstamo OK | Llama a la API con (libro, socio), recarga las listas y limpia el campo. |
| UF-04 | `prestar_SinLibroElegido_NoLlamaALaApi` | No hay libro elegido | No llama a la API. |
| UF-05 | `devolver_ClickEnDevolver_LlamaALaApiConElIdDelPrestamo` | Click en "Devolver" | Llama a la API con el id del préstamo. |
| UF-06 | `crearLibro_ApiOk_LimpiaElFormularioYRecarga` | Alta OK | Envía el libro y limpia el formulario. |
| UF-07 | `crearLibro_ApiRechazaPorValidacion_MuestraElTitleDelError` | La API responde 400 de validación (`title`) | Se muestra el error de validación. |
| UF-08 | `recargar_ApiCaida_MuestraErrorGenerico` | La API no responde (status 0) | Se muestra "No se pudo conectar con la API." |

### Servicio HTTP (`biblioteca.service.spec.ts`)
Con **HttpTestingController**: se verifica URL, método y body sin hacer requests reales.

| ID | Test | Resultado esperado |
|---|---|---|
| UF-09 | `getLibros_ApiResponde_HaceGetALaUrlDeEnvironment` | `GET {apiUrl}/api/libros` |
| UF-10 | `prestar_LibroYSocio_HacePostConLibroIdYSocio` | `POST {apiUrl}/api/prestamos` con `{ libroId, socio }` |
| UF-11 | `devolver_IdDePrestamo_HacePostAlEndpointDevolver` | `POST {apiUrl}/api/prestamos/7/devolver` |
| UF-12 | `crearLibro_LibroNuevo_HacePostConElLibro` | `POST {apiUrl}/api/libros` con el libro |

---

## Integración (5): `BibliotecaAngular/cypress/e2e/biblioteca.cy.ts`

Manejan **la pantalla real**: navegador → front (nginx) → API → SQL Server. Cada test **crea sus propios datos** con nombres únicos (`Libro-<timestamp>`), así que no depende de lo que haya en la base y se puede repetir.

| ID | Test | Pasos | Resultado esperado |
|---|---|---|---|
| IT-01 | `crearLibro_DatosValidos_ApareceEnLaTablaConSuStock` | Crear un libro con stock 3 | Aparece en la tabla con stock 3. |
| IT-02 | `prestar_LibroConStock_BajaElStockYLaDevolucionEsA14Dias` | Libro con stock 2 → prestar | Stock 1. La fila del préstamo muestra la devolución 14 días después del préstamo. |
| IT-03 | `prestar_LibroSinStock_MuestraErrorYNoCreaElPrestamo` | Libro con stock 1 → presta el socio A → intenta el socio B | Error "no tiene stock". No aparece el préstamo de B. El stock sigue en 0. |
| IT-04 | `prestar_SocioConTresPrestamosActivos_MuestraErrorAlCuarto` | Libro con stock 10 → el mismo socio presta 3 veces → intenta un 4.º | Error "ya tiene 3 préstamos activos". Hay 3 préstamos y stock 7. |
| IT-05 | `devolver_PrestamoActivo_SubeElStockYQuedaComoDevuelto` | Libro con stock 1 → prestar → "Devolver" | El stock vuelve a 1 y la fila dice "Devuelto". |

---

## Cómo se corren

| Nivel | Local | Pipeline |
|---|---|---|
| Unitarios back | `dotnet test Biblioteca.sln` | `BuildDotnet` (en cada PR y push a `main`) |
| Unitarios front | `npm run test:ci` (en `BibliotecaAngular/`) | `BuildAngular` (en cada PR y push a `main`) |
| Integración | `.\levantar.ps1` y después `npx cypress run` (en `BibliotecaAngular/`) | `IntegrationTestsLocal` (en cada push a `main`) |

## Qué pasa si un test unitario falla

1. `dotnet test` (o `ng test`) termina con error y **el job de build falla**. Sin `continue-on-error`, los pasos siguientes del job (`dotnet publish`, subir `drop-back`) no corren.
2. El reporte del Summary marca **cuál** test falló, con el valor esperado y el obtenido.
3. Los jobs que dependen del build (`IntegrationTestsLocal`, `DockerBuildAndPush` y el deploy) quedan **salteados**.
4. En un PR, la protección de `main` **bloquea el merge** hasta que el test vuelva a pasar.

Ver decisiones 31 y 35b en [decisiones.md](decisiones.md).
