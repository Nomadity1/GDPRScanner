import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],

  test: {
    // Keep API tests independent of local .env files and deployment settings.
    env: { VITE_API_BASE_URL: "https://localhost:7059/api" },
    // Simulate a browser environment for React component tests.
    environment: "jsdom",

    // Load shared setup before running each test file.
    setupFiles: ["./src/test/setup.js"],
  },
});