// La URL de la API NO se fija en el build: se lee de window['env'].apiUrl,
// que define assets/env.js (cargado en index.html antes que Angular).
// Si no está (ej: en los tests de Karma), usa la de desarrollo local.
export const environment = {
  apiUrl:
    typeof window !== 'undefined' && window.env && window.env.apiUrl
      ? window.env.apiUrl
      : 'http://localhost:5000', // Valor por defecto
};
