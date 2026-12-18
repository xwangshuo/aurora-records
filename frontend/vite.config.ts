import vue from '@vitejs/plugin-vue'
import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'

// Vite 配置：开发端口固定 4000，/api 代理到后端 5000
export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    // 同时监听 IPv4 与 IPv6 回环，避免 localhost 解析到 127.0.0.1 时连接被拒
    host: true,
    port: 4000,
    strictPort: true,
    proxy: {
      '/api': {
        target: 'http://127.0.0.1:5000',
        changeOrigin: true,
      },
      // SignalR 需要 WebSocket 升级，单独代理 /hubs
      '/hubs': {
        target: 'http://127.0.0.1:5000',
        changeOrigin: true,
        ws: true,
      },
    },
  },
})
