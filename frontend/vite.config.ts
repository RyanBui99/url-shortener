import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// The backend's http port from backend/UrlShortener.Api/Properties/launchSettings.json.
const backendDevelopmentUrl = 'http://localhost:5185'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  // The API serves its wwwroot, so the built app and the short links share one origin.
  build: {
    outDir: '../backend/UrlShortener.Api/wwwroot',
    emptyOutDir: true,
  },
  server: {
    proxy: {
      '/api': backendDevelopmentUrl,
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
  },
})
