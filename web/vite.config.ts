/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { createHash } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { defineConfig } from 'vite'

// A fingerprint of the API's data shapes. Results saved on a phone for offline use (src/api/persist.ts) are kept
// across app updates unless this changes, i.e. unless the saved data could no longer fit the app.
const apiSchemaHash = createHash('sha256').update(readFileSync('openapi/GreenBelt.Api.json')).digest('hex').slice(0, 12)

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  define: { __API_SCHEMA_HASH__: JSON.stringify(apiSchemaHash) },

  server: {
    port: 5173,
    strictPort: true,
    // During development the browser only ever talks to Vite (localhost:5173). Vite forwards /api/* to the
    // ASP.NET API. To the browser the app and the API are the same origin, so:
    //   - the sign-in cookie (SameSite=Strict, HttpOnly) is sent with API calls automatically
    //   - no CORS configuration is needed
    // In production the same effect comes from hosting both under one site (phase 6).
    proxy: {
      '/api': 'http://localhost:5190',
      // SignalR (live results). ws: true lets the WebSocket upgrade through the proxy as well as plain requests.
      '/hubs': { target: 'http://localhost:5190', ws: true },
    },
  },

  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
})
