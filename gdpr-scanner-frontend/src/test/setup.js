import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach } from "vitest";

// Remove rendered components after each test to keep tests isolated.
afterEach(() => {
  cleanup();
});