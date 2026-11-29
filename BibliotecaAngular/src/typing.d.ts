// Le dice a TypeScript que window tiene la propiedad env (la define assets/env.js).
interface Window {
  env?: {
    apiUrl: string;
    version?: string; // commit desplegado (lo usa el pipeline, no la app)
  };
}
