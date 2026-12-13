declare global {
  interface Window {
    __ORLESS_API__?: string;
  }
}

/** URL base da API, definida em public/config.js. */
export const API_URL: string = (window.__ORLESS_API__ ?? 'http://localhost:5000').replace(/\/+$/, '');
