import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getConsentResult } from "../api/scanApi";
import ConsentResultLoader from "./ConsentResultLoader";

vi.mock("../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test("shows loading followed by consent evidence", async () => {
  let resolve;
  getConsentResult.mockReturnValue(new Promise((done) => { resolve = done; }));
  render(<ConsentResultLoader scanId="one" />);
  expect(screen.getByRole("status")).toHaveTextContent("Loading consent result...");
  await act(async () => resolve({ consent: { detectionStatus: "Detected" } }));
  expect(screen.getByText("A cookie or consent banner was detected.")).toBeInTheDocument();
});

test("shows a request error separately from a detection result", async () => {
  getConsentResult.mockRejectedValue(new Error("Could not load the consent result."));
  render(<ConsentResultLoader scanId="one" />);
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the consent result.");
  expect(screen.queryByText("Not detected")).not.toBeInTheDocument();
});

test("shows null data as unavailable", async () => {
  getConsentResult.mockResolvedValue({ consent: null });
  render(<ConsentResultLoader scanId="one" />);
  expect(await screen.findByText("Consent result is not available for this scan.")).toBeInTheDocument();
});

test("aborts obsolete requests and ignores a late response from the previous scan", async () => {
  let resolveFirst;
  getConsentResult.mockReturnValueOnce(new Promise((resolve) => { resolveFirst = resolve; }));
  getConsentResult.mockResolvedValueOnce({ consent: { detectionStatus: "NotDetected" } });
  const { rerender } = render(<ConsentResultLoader scanId="one" />);
  const firstSignal = getConsentResult.mock.calls[0][1];
  rerender(<ConsentResultLoader scanId="two" />);
  expect(firstSignal.aborted).toBe(true);
  expect(await screen.findByText("No cookie or consent banner was detected on the scanned page.")).toBeInTheDocument();
  await act(async () => resolveFirst({ consent: { detectionStatus: "Detected" } }));
  expect(screen.queryByText("A cookie or consent banner was detected.")).not.toBeInTheDocument();
});

test("aborts when leaving the page", () => {
  getConsentResult.mockReturnValue(new Promise(() => {}));
  const { unmount } = render(<ConsentResultLoader scanId="one" />);
  const signal = getConsentResult.mock.calls[0][1];
  unmount();
  expect(signal.aborted).toBe(true);
});
