import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: {
      '@schedules': fileURLToPath(new URL('../backend/TrainSystem.Api/Data/Import/JourneysByType', import.meta.url)),
    },
  },
  server: {
    proxy: {
      '/api': {
        target: 'http://localhost:5080',
        changeOrigin: true,
      },
    },
    fs: {
      allow: [fileURLToPath(new URL('..', import.meta.url))],
    },
  },
})
