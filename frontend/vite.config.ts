import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  server: {
    // Same origin as the API in development, as in production (needed for the session cookie).
    proxy: { '/api': 'http://localhost:5227' },
  },
  test: {
    testTimeout: 20_000,
    environment: 'jsdom',
    setupFiles: './src/test/setup.ts',
  },
})
