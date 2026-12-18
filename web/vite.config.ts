/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],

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
