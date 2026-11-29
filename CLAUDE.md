\# Contexto

Trabajo integrador de Ingeniería del Software 3 (UCC). Rindo el 4/12.

En la defensa me evalúan que entienda y justifique cada decisión, no el proyecto en sí.

Por eso: código simple, nada de sobreingeniería, y cada paso del pipeline

comentado en español explicando QUÉ hace y POR QUÉ.



\# La app: "Biblioteca"

\- Backend: .NET 8 Web API + EF Core + SQL Server. Carpeta: BibliotecaApi/

\- Tests back: BibliotecaApi.Tests/ con xUnit + Moq + EF Core InMemory.

\- Frontend: Angular. Carpeta: BibliotecaAngular/

\- Tests front: Jasmine + Karma (ChromeHeadless), karma-junit-reporter

&#x20; (salida test-results/test-results.xml) y cobertura con karma-coverage.

\- Tests de integración: Cypress dentro de BibliotecaAngular/, reporter JUnit

&#x20; en cypress/results/\*.xml, baseUrl por parámetro --env/--config.

\- Entidades: Libro (Id, Titulo, Autor, Stock) y Prestamo (Id, LibroId, Socio,

&#x20; FechaPrestamo, FechaDevolucion, Devuelto).

\- Reglas de negocio (en una capa de servicio, para testear con mocks):

&#x20; \* No se presta un libro con Stock 0.

&#x20; \* Un socio no puede tener más de 3 préstamos activos.

&#x20; \* FechaDevolucion = FechaPrestamo + 14 días.

&#x20; \* Al prestar baja el stock; al devolver sube.

\- Nombres de tests: Metodo\_Escenario\_ResultadoEsperado, patrón AAA.



\# Pipeline: GitHub Actions, MISMA estructura y vocabulario que referencia/azure-pipelines.yml

\- Archivo: .github/workflows/ci-cd.yml

\- Bloque env: arriba con los mismos nombres de variables que el pipeline viejo

&#x20; (acrLoginServer, acrName, backImageName, frontImageName, ResourceGroupName,

&#x20; WebAppApiNameContainersQA, etc.).

\- Jobs con los mismos nombres que mis stages: BuildDotnet, BuildAngular,

&#x20; DockerBuildAndPush, DeployImagesToAppServiceQA, IntegrationTests,

&#x20; DeployImagesToAppServicePROD. Encadenados con needs.

\- Igual que antes: el build publica artefactos (drop-back, drop-front) y

&#x20; DockerBuildAndPush construye las imágenes A PARTIR de esos artefactos,

&#x20; con Dockerfiles en docker/api/dockerfile y docker/front/dockerfile.

&#x20; Front servido con nginx, API\_URL configurable en runtime por variable de entorno.

\- Registro: Azure Container Registry. Deploy: Azure App Service (solo App Service, no ACI).

\- En cada step, comentario con el equivalente en Azure DevOps

&#x20; (ej: "# ADO: PublishTestResults@2").



\# Correcciones respecto al pipeline viejo (obligatorias)

\- Cero secretos en el repo: connection strings y credenciales en GitHub Secrets

&#x20; (AZURE\_CREDENTIALS, CNN\_STRING\_QA, CNN\_STRING\_PROD).

\- Tag de imágenes = github.sha (no latest).

\- Sin continueOnError en tests: un test unitario que falla corta todo.

\- PROD depende de IntegrationTests (no solo del deploy a QA).

\- PROD usa environment "production" con aprobación manual (required reviewers).

\- QA y PROD con bases de datos separadas.

\- Disparadores: pull\_request a main -> solo build + tests unitarios.

&#x20; push a main (merge del PR aprobado) -> pipeline completo.

\- Informes de tests con dorny/test-reporter; cobertura subida como artefacto.



\# Reglas de trabajo

\- Trabajá por fases. Al terminar cada una: parás, me explicás en criollo qué hiciste

&#x20; y por qué, y me decís cómo probarlo localmente. No avances sin mi OK.

\- NO crees recursos en Azure por tu cuenta: dame los comandos az y yo los corro.

\- Después de cada fase, agregá a decisiones.md lo decidido con el formato:

&#x20; Decisión / Alternativas / Por qué / (si aplica) Qué cambié respecto a los TPs.

# Detalles técnicos que no hay que olvidar

\- .NET 8 escucha en 8080 dentro del contenedor: el Dockerfile expone 8080

&#x20; y en App Service se configura WEBSITES\_PORT=8080.

\- CORS en la API: orígenes permitidos por variable de entorno

&#x20; (localhost en local, URL del front de QA y PROD en Azure).

\- La API aplica migraciones de EF Core al arrancar (Database.Migrate()),

&#x20; así las bases nuevas de Azure quedan con las tablas creadas.

\- Los tests de Cypress crean sus propios datos; no dependen de datos previos.

\- API\_URL del front en runtime: usar el MISMO mecanismo que en

&#x20; referencia/trabajo-practico-08.md, para que pueda explicarlo.

\- Todos los jobs en ubuntu-latest.

\- Trabajo solo y GitHub no deja aprobar el PR propio: proteger main exigiendo

&#x20; PR + checks en verde, con 0 aprobaciones. La aprobación manual real está en PROD.

&#x20; Documentarlo en decisiones.md.

\- docker-compose local tiene que poder levantarse con un solo comando

&#x20; (si los Dockerfiles usan artefactos publicados, un script que publique antes).

