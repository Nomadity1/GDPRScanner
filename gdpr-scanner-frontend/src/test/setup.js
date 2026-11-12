import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach } from "vitest";
import { changeReportLanguage } from "../i18n";

// Remove rendered components after each test to keep tests isolated.
afterEach(() => {
  cleanup();
  changeReportLanguage("en");
});