// src/generate-env.js  (mismo mecanismo que el TP08 / repo CrudAngularConEnvironment)
// Genera public/assets/env.js, que el navegador carga ANTES que Angular (ver index.html)
// y deja la URL de la API en window['env'].apiUrl.
// Corre solo antes de `npm start` y `npm run build` (ver scripts de package.json).
//
// Toma la variable de entorno API_URL o usa la de desarrollo local.
// En el contenedor nginx este archivo se vuelve a escribir al arrancar con el API_URL
// del App Service (ver docker/front/dockerfile): así la URL se cambia DESPUÉS del build.
const fs = require('fs');

// URL BASE de la API (sin /api/...): el servicio le agrega /api/libros o /api/prestamos.
const apiUrl = process.env.API_URL || 'http://localhost:5000';

// version: el commit desplegado. La app no la usa; el pipeline la lee para confirmar
// que App Service ya está sirviendo la imagen nueva (en local queda "local").
const version = process.env.APP_VERSION || 'local';

const envConfig = `window['env'] = { apiUrl: '${apiUrl}', version: '${version}' };\n`;

fs.mkdirSync('public/assets', { recursive: true });
fs.writeFileSync('public/assets/env.js', envConfig);
console.log('Archivo env.js generado correctamente con apiUrl =', apiUrl);
