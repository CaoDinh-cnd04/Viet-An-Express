import { readFileSync } from 'node:fs';
import { fileURLToPath, URL } from 'node:url';
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// Trang dev dev.vietanexpress.com.vn — app riêng, dùng chung node_modules của web/.
// Dev: http://localhost:5174, proxy /api + /open (link nhãn) sang backend :3000. Build: web/dist-dev-portal.
const docs = fileURLToPath(new URL('../docs/OPEN_API.html', import.meta.url));

export default defineConfig({
  root: fileURLToPath(new URL('.', import.meta.url)),
  plugins: [
    react(),
    // Tài liệu Open API (web/docs/OPEN_API.html) phục vụ ở /tai-lieu.html — 1 nguồn, không chép tay.
    {
      name: 'open-api-docs',
      configureServer(server) {
        server.middlewares.use('/tai-lieu.html', (_req, res) => {
          res.setHeader('Content-Type', 'text/html; charset=utf-8');
          res.end(readFileSync(docs));
        });
      },
      generateBundle() {
        this.emitFile({ type: 'asset', fileName: 'tai-lieu.html', source: readFileSync(docs) });
      }
    }
  ],
  server: {
    port: 5174,
    // DEV_API: đổi backend khi cần (mặc định :3000).
    proxy: { '/api': process.env.DEV_API ?? 'http://localhost:3000', '/open': process.env.DEV_API ?? 'http://localhost:3000' }
  },
  build: { outDir: '../dist-dev-portal', emptyOutDir: true, sourcemap: false }
});
