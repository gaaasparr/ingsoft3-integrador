# BibliotecaAngular

Front de Biblioteca (Angular 22) con tests Jasmine/Karma y tests de integración con Cypress.

Cómo correrlo, testearlo y desplegarlo: ver el [README principal](../README.md).

Atajos (desde esta carpeta):

| Comando | Qué hace |
|---|---|
| `npm start` | Genera `assets/env.js` y levanta `ng serve` en http://localhost:4200 |
| `npm run build` | Genera `assets/env.js` y compila en `dist/biblioteca-angular/browser` |
| `npm run test:ci` | Tests unitarios en ChromeHeadless con cobertura y JUnit |
| `npx cypress run --env baseUrl=<url-del-front>` | Tests de integración contra un front levantado |
