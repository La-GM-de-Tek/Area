import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

const proxy = {
  "/api": {
    target: "http://localhost:8080",
    rewrite: (path: string) => path.replace(/^\/api/, ""),
  },
};

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { port: 8081, proxy },
  preview: { port: 8081, proxy },
  test: {
    environment: "jsdom",
    // Les tests Playwright (e2e/) tournent dans un vrai navigateur, pas dans Vitest.
    include: ["src/**/*.test.{ts,tsx}"],
    setupFiles: ["./src/test/setup.ts"],
  },
});
