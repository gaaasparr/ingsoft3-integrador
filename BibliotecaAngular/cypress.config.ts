import { defineConfig } from 'cypress';

// Tests de integración (E2E): manejan el front real en un navegador, que a su vez
// llama a la API real con su base real. Se corren contra el stack local
// (docker compose) o contra QA en el pipeline.
export default defineConfig({
  e2e: {
    // URL del FRONT. Por defecto el de docker compose; se cambia por parámetro:
    //   npx cypress run --config baseUrl=https://<front-qa>.azurewebsites.net
    //   npx cypress run --env baseUrl=https://<front-qa>.azurewebsites.net   (como en el TP)
    baseUrl: 'http://localhost:8080',
    setupNodeEvents(on, config) {
      // Acepta también --env baseUrl=... (lo que usaba el pipeline del TP08).
      if (config.env['baseUrl']) {
        config.baseUrl = config.env['baseUrl'];
      }
      return config;
    },
    // Contra Azure, el App Service puede tardar en "despertar" (cold start).
    defaultCommandTimeout: 15000,
    pageLoadTimeout: 120000,
    // Reintenta 1 vez en CI (cypress run) por fallas de red puntuales; nunca en modo interactivo.
    retries: { runMode: 1, openMode: 0 },
    video: false,
    // Sin archivo de soporte: los helpers están en el mismo spec, a la vista.
    supportFile: false,
  },
  // Reporter JUnit: un XML por spec en cypress/results/ (lo publica dorny/test-reporter).
  reporter: 'junit',
  reporterOptions: {
    mochaFile: 'cypress/results/results-[hash].xml',
    toConsole: false,
  },
});
