import react from '@vitejs/plugin-react';
import { defineConfig, loadEnv } from 'vite';
import { mockEditor } from './mocks/editorMiddleware.js';

export default defineConfig(({ mode }) => {
  const mock = mode === 'mock';
  const {
    PIXELFLOW_API_TARGET = 'http://localhost:5193',
    PIXELFLOW_SIGNALR_TARGET = 'http://localhost:8081',
  } = loadEnv(mode, process.cwd(), 'PIXELFLOW_');
  const proxy = mock ? undefined : {
    '/api': PIXELFLOW_API_TARGET,
    '/hubs': { target: PIXELFLOW_SIGNALR_TARGET, ws: true },
  };

  return {
    plugins: [react(), ...(mock ? [mockEditor()] : [])],
    server: {
      host: '127.0.0.1',
      strictPort: true,
      proxy,
    },
    preview: {
      host: '127.0.0.1',
      strictPort: true,
      proxy,
    },
  };
});
