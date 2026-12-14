import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// The admin web calls /admin/api on its own origin. In development Vite forwards it to the API server.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { '/admin/api': process.env.MUSIC_TYCOON_API ?? 'http://127.0.0.1:8080' },
  },
})
