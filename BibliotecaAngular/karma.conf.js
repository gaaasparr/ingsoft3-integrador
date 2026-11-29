// Configuración de Karma (corre los tests Jasmine en un navegador).
// La usan tanto `npm test` local como el pipeline.

module.exports = function (config) {
  config.set({
    basePath: '',
    frameworks: ['jasmine'],
    plugins: [
      require('karma-jasmine'),
      require('karma-chrome-launcher'),
      require('karma-jasmine-html-reporter'),
      require('karma-coverage'),
      // JUnit: genera un XML de resultados que el pipeline publica (dorny/test-reporter).
      require('karma-junit-reporter'),
    ],
    client: {
      jasmine: {},
    },
    jasmineHtmlReporter: {
      suppressAll: true,
    },
    // Cobertura: lcov (lcov.info + reporte HTML) para subir como artefacto,
    // y text-summary para verla en la consola / en el log del pipeline.
    coverageReporter: {
      dir: require('path').join(__dirname, './coverage'),
      subdir: '.',
      reporters: [{ type: 'lcov' }, { type: 'text-summary' }],
    },
    // Mismo archivo que en el pipeline viejo: test-results/test-results.xml
    junitReporter: {
      outputDir: require('path').join(__dirname, './test-results'),
      outputFile: 'test-results.xml',
      useBrowserName: false,
    },
    reporters: ['progress', 'kjhtml', 'junit'],
    // ChromeHeadless: sin ventana, sirve en el agente de CI (que no tiene pantalla).
    browsers: ['ChromeHeadless'],
    restartOnFileChange: true,
  });
};
