import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getConsentResult } from "../api/scanApi";
import ConsentResultLoader from "./ConsentResultLoader";

vi.mock("../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test("shows loading followed by consent evidence", async () => {
  let resolve;
  getConsentResult.mockReturnValue(new Promise((done) => { resolve = done; }));
  render(<ConsentResultLoader scanId="one" />);
  expect(screen.getByRole("status")).toHaveTextContent("Checking the cookie banner result…");
  await act(async () => resolve({ consent: { detectionStatus: "Detected" } }));
  expect(within(screen.getByRole("row", { name: /Cookie banner found/ })).getByText("Found")).toBeVisible();
});

test("shows a request error separately from a detection result", async () => {
  getConsentResult.mockRejectedValue(new Error("API request failed."));
  render(<ConsentResultLoader scanId="one" />);
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the cookie banner result.");
  expect(screen.queryByText("Not found")).not.toBeInTheDocument();
  expect(screen.getByText("API request failed.")).not.toBeVisible();
  fireEvent.click(screen.getByText("Show error details"));
  expect(screen.getByText("API request failed.")).toBeVisible();
});

test("shows null data as unavailable", async () => {
  getConsentResult.mockResolvedValue({ consent: null });
  render(<ConsentResultLoader scanId="one" />);
  expect(await screen.findByText("Result unavailable")).toBeVisible();
});

test("aborts obsolete requests and ignores a late response from the previous scan", async () => {
  let resolveFirst;
  getConsentResult.mockReturnValueOnce(new Promise((resolve) => { resolveFirst = resolve; }));
  getConsentResult.mockResolvedValueOnce({ consent: { detectionStatus: "NotDetected" } });
  const { rerender } = render(<ConsentResultLoader scanId="one" />);
  const firstSignal = getConsentResult.mock.calls[0][1];
  rerender(<ConsentResultLoader scanId="two" />);
  expect(firstSignal.aborted).toBe(true);
  expect(await screen.findByText("Not found")).toBeVisible();
  await act(async () => resolveFirst({ consent: { detectionStatus: "Detected" } }));
  expect(screen.queryByText("Found")).not.toBeInTheDocument();
});

test("aborts when leaving the page", () => {
  getConsentResult.mockReturnValue(new Promise(() => {}));
  const { unmount } = render(<ConsentResultLoader scanId="one" />);
  const signal = getConsentResult.mock.calls[0][1];
  unmount();
  expect(signal.aborted).toBe(true);
});
