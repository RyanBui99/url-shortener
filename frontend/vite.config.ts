import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// The backend's http port from backend/UrlShortener.Api/Properties/launchSettings.json.
const backendDevelopmentUrl = 'http://localhost:5185'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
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
