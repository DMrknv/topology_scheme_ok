import { defineConfig } from 'vite';
export default defineConfig({
  base: './',
  esbuild: { jsx: 'automatic' },
  preview: { host: '0.0.0.0', allowedHosts: ['.e2b.app'], port: 4173, strictPort: true },
  server: { host: '0.0.0.0', allowedHosts: ['.e2b.app'] },
});
