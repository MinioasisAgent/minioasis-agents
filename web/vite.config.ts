import { fileURLToPath } from "node:url";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

// The backend's address in development: the one that
// `dotnet run --no-launch-profile` uses (docs/running.md). In production nginx takes this place
// (FE-004, and nginx/minioasis.conf).
const backend = "http://localhost:5000";

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },
  server: {
    proxy: {
      "/api/": { target: backend },
    },
  },
  preview: {
    proxy: {
      "/api/": { target: backend },
    },
  },
  test: {
    environment: "node",
    include: ["src/**/*.test.ts"],
  },
});
