import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Dev server přeposílá /api na ASP.NET Core → prohlížeč mluví s jedním originem (cookie, žádné CORS),
// stejně jako v produkci, kde API servíruje i build Reactu.
const apiTarget = process.env.API_URL ?? 'http://localhost:5157'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  build: {
    outDir: 'dist',
  },
  server: {
    port: 5173,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: true, secure: false },
      '/signin-google': { target: apiTarget, changeOrigin: true, secure: false },
      '/cal': { target: apiTarget, changeOrigin: true, secure: false },
    },
  },
})
