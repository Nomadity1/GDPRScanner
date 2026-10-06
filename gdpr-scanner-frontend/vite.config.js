import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],

  test: {
    // Simulate a browser environment for React component tests.
    environment: "jsdom",

    // Load shared setup before running each test file.
    setupFiles: ["./src/test/setup.js"],
  },
});