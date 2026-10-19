import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getRejectResult } from "../api/scanApi";
import RejectResultLoader from "./RejectResultLoader";

vi.mock("../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test("shows loading followed by the Reject result", async () => {
  let resolve;
  getRejectResult.mockReturnValue(new Promise((done) => { resolve = done; }));
  render(<RejectResultLoader scanId="one" />);
  expect(screen.getByRole("status")).toHaveTextContent("Loading Reject result...");
  await act(async () => resolve({ reject: { status: "ControlMissing" } }));
  expect(screen.getByText("No usable direct Reject control was identified. Rejecting through cookie settings may require additional steps.")).toBeInTheDocument();
  expect(getRejectResult).toHaveBeenCalledWith("one", expect.any(AbortSignal));
});

test("distinguishes a request failure from a missing Reject button", async () => {
  getRejectResult.mockRejectedValue(new Error("Could not load the Reject result."));
  render(<RejectResultLoader scanId="one" />);
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the Reject result.");
  expect(screen.queryByText("Direct Reject unavailable")).not.toBeInTheDocument();
});

test("shows null results as unavailable", async () => {
  getRejectResult.mockResolvedValue({ reject: null });
  render(<RejectResultLoader scanId="one" />);
  expect(await screen.findByText("Reject result is not available for this scan.")).toBeInTheDocument();
});

test("ignores a late response after changing scan", async () => {
  let resolveFirst;
  getRejectResult.mockReturnValueOnce(new Promise((resolve) => { resolveFirst = resolve; }));
  getRejectResult.mockResolvedValueOnce({ reject: { status: "ControlMissing" } });
  const { rerender } = render(<RejectResultLoader scanId="one" />);
  const firstSignal = getRejectResult.mock.calls[0][1];
  rerender(<RejectResultLoader scanId="two" />);
  expect(firstSignal.aborted).toBe(true);
  expect(await screen.findByText("Direct Reject unavailable")).toBeInTheDocument();
  await act(async () => resolveFirst({ reject: { status: "Completed" } }));
  expect(screen.queryByText("Measurement completed")).not.toBeInTheDocument();
});

test("cancels the request when unmounted", () => {
  getRejectResult.mockReturnValue(new Promise(() => {}));
  const { unmount } = render(<RejectResultLoader scanId="one" />);
  const signal = getRejectResult.mock.calls[0][1];
  unmount();
  expect(signal.aborted).toBe(true);
});
