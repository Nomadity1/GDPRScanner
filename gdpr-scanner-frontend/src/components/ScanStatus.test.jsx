import { StrictMode } from "react";
import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import ScanStatus from "./ScanStatus";
import { changeReportLanguage } from "../i18n";
import { cancelScan, getScanStatus, getPrivacyPolicyResult } from "../api/scanApi";
import PrivacyPolicyResultLoader from "./PrivacyPolicyResultLoader";
import { createScanHubConnection } from "../api/signalRClient";

// Replace network dependencies with controlled test doubles.
vi.mock("../api/scanApi");
vi.mock("../api/signalRClient");

let connection;

test("loads the privacy result only after a Completed update", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";
  getScanStatus.mockResolvedValue({ scanId, status: "Queued", errorMessage: null });
  getPrivacyPolicyResult.mockResolvedValue({
    scanId,
    scannedUrl: "https://example.com/start",
    status: "Completed",
    findings: [{
      id: "finding-1",
      type: "ManualReviewRequired",
      title: "Review the detected policy",
      description: "The policy needs manual assessment.",
      evidence: [{
        observationId: "observation-1",
        sourceUrl: "https://example.com/source",
        text: "Integritetspolicy",
      }],
    }],
    policy: {
      detectionStatus: "Found",
      policyUrl: "https://example.com/privacy",
      retrievalStatus: "Succeeded",
    },
  });

  // Use the real loader so the test verifies when its API request starts.
  render(
    <ScanStatus scanId={scanId}>
      <PrivacyPolicyResultLoader scanId={scanId} />
    </ScanStatus>,
  );

  expect(await screen.findByText("Waiting for the scan to start...")).toBeInTheDocument();
  expect(getPrivacyPolicyResult).not.toHaveBeenCalled();

  const handleStatusChanged = connection.on.mock.calls.find(
    ([eventName]) => eventName === "ScanStatusChanged",
  )[1];

  // Running scans must not request a result that is still being produced.
  act(() => {
    handleStatusChanged({ scanId, status: "Running", errorMessage: null });
  });
  expect(screen.getByText("Scanning...")).toBeInTheDocument();
  expect(getPrivacyPolicyResult).not.toHaveBeenCalled();

  await act(async () => {
    handleStatusChanged({ scanId, status: "Completed", errorMessage: null });
  });

  expect(await screen.findByRole("link", { name: "Open privacy policy" })).toHaveAttribute(
    "href", "https://example.com/privacy",
  );
  // Verify the actual loader renders the result received after completion.
  expect(screen.getByText("Scanned URL:").closest("p")).toHaveTextContent(
    "https://example.com/start",
  );
  expect(screen.getByRole("heading", { name: "Manual review required" })).toBeInTheDocument();
  expect(screen.getByText("Review the detected policy")).toBeInTheDocument();
  expect(screen.getByText("The policy needs manual assessment.")).toBeInTheDocument();
  expect(screen.getByText("Integritetspolicy")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "https://example.com/source" })).toHaveAttribute(
    "href", "https://example.com/source",
  );
  expect(getPrivacyPolicyResult).toHaveBeenCalledTimes(1);
  expect(getPrivacyPolicyResult).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
});

beforeEach(() => {
  vi.resetAllMocks();

  // Simulate a successful connection without contacting the API.
  connection = {
    on: vi.fn(),
    off: vi.fn(),
    onreconnecting: vi.fn(),
    onreconnected: vi.fn(),
    onclose: vi.fn(),
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
  };

  createScanHubConnection.mockReturnValue(connection);
});

test("shows a scan that completed before subscription", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";

  // The scan is already completed when the GET request returns.
  getScanStatus.mockResolvedValue({
    scanId,
    status: "Completed",
    errorMessage: null,
  });

  render(<ScanStatus scanId={scanId} />);

  // No SignalR event is sent: the displayed status must come from GET.
  expect(await screen.findByText("Scan completed.")).toBeInTheDocument();

  expect(connection.invoke).toHaveBeenCalledWith("SubscribeToScan", scanId);
  expect(getScanStatus).toHaveBeenCalledWith(scanId);
});

test("resubscribes and refreshes status after reconnection", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";

  // Return Running initially and Completed after reconnection.
  getScanStatus
    .mockResolvedValueOnce({
      scanId,
      status: "Running",
      errorMessage: null,
    })
    .mockResolvedValueOnce({
      scanId,
      status: "Completed",
      errorMessage: null,
    });

  render(<ScanStatus scanId={scanId} />);

  expect(await screen.findByText("Scanning...")).toBeInTheDocument();

  // Retrieve the callbacks registered by the component.
  const handleReconnecting = connection.onreconnecting.mock.calls[0][0];
  const handleReconnected = connection.onreconnected.mock.calls[0][0];

  act(() => {
    handleReconnecting();
  });

  expect(screen.getByText("Live updates: Reconnecting...")).toBeInTheDocument();

  // Simulate SignalR successfully reconnecting.
  await act(async () => {
    handleReconnected();
  });

  expect(await screen.findByText("Scan completed.")).toBeInTheDocument();

  expect(connection.invoke).toHaveBeenCalledTimes(2);
  expect(connection.invoke).toHaveBeenLastCalledWith("SubscribeToScan", scanId);
  expect(getScanStatus).toHaveBeenCalledTimes(2);
  expect(getScanStatus).toHaveBeenLastCalledWith(scanId);

  expect(
    screen.queryByText("Live updates: Reconnecting..."),
  ).not.toBeInTheDocument();
});

test("does not overwrite a live update with an older GET response", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";
  let resolveStatus;

  // Keep the GET request pending until the test resolves it.
  getScanStatus.mockReturnValue(
    new Promise((resolve) => {
      resolveStatus = resolve;
    }),
  );

  render(<ScanStatus scanId={scanId} />);

  // Wait until subscription is complete and GET has started.
  await vi.waitFor(() => {
    expect(getScanStatus).toHaveBeenCalledWith(scanId);
  });

  const handleStatusChanged = connection.on.mock.calls.find(
    ([eventName]) => eventName === "ScanStatusChanged",
  )[1];

  // Receive a newer status through SignalR while GET is still pending.
  act(() => {
    handleStatusChanged({
      scanId,
      status: "Completed",
      errorMessage: null,
    });
  });

  expect(screen.getByText("Scan completed.")).toBeInTheDocument();

  // The delayed GET response contains an older status.
  await act(async () => {
    resolveStatus({
      scanId,
      status: "Running",
      errorMessage: null,
    });
  });

  // The newer status must remain visible.
  expect(screen.getByText("Scan completed.")).toBeInTheDocument();
  expect(screen.queryByText("Scanning...")).not.toBeInTheDocument();
});

test("removes the status handler and stops the connection on unmount", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";

  getScanStatus.mockResolvedValue({
    scanId,
    status: "Running",
    errorMessage: null,
  });

  const { unmount } = render(<ScanStatus scanId={scanId} />);

  expect(await screen.findByText("Scanning...")).toBeInTheDocument();

  // Find the exact handler registered by the component.
  const handleStatusChanged = connection.on.mock.calls.find(
    ([eventName]) => eventName === "ScanStatusChanged",
  )[1];

  // Simulate leaving the page.
  unmount();

  // Remove the same handler and close this component's connection.
  expect(connection.off).toHaveBeenCalledWith(
    "ScanStatusChanged",
    handleStatusChanged,
  );
  // stop() runs after start() has settled, so wait for it.
  await waitFor(() => expect(connection.stop).toHaveBeenCalledTimes(1));
});

test("switches subscriptions and ignores updates from the previous scan", async () => {
  const firstId = "11111111-1111-1111-1111-111111111111";
  const secondId = "22222222-2222-2222-2222-222222222222";
  const firstConnection = connection;

  // Give the second scan its own connection.
  const secondConnection = {
    on: vi.fn(),
    off: vi.fn(),
    onreconnecting: vi.fn(),
    onreconnected: vi.fn(),
    onclose: vi.fn(),
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
  };

  createScanHubConnection
    .mockReturnValueOnce(firstConnection)
    .mockReturnValueOnce(secondConnection);

  getScanStatus.mockImplementation(async (scanId) => ({
    scanId,
    status: scanId === firstId ? "Running" : "Queued",
    errorMessage: null,
  }));

  const { rerender } = render(<ScanStatus scanId={firstId} />);

  expect(await screen.findByText("Scanning...")).toBeInTheDocument();

  const oldHandler = firstConnection.on.mock.calls.find(
    ([eventName]) => eventName === "ScanStatusChanged",
  )[1];

  // Simulate the user starting another scan.
  rerender(<ScanStatus scanId={secondId} />);

  expect(
    await screen.findByText("Waiting for the scan to start..."),
  ).toBeInTheDocument();

  expect(firstConnection.off).toHaveBeenCalledWith(
    "ScanStatusChanged",
    oldHandler,
  );
  expect(firstConnection.stop).toHaveBeenCalledTimes(1);
  expect(secondConnection.invoke).toHaveBeenCalledWith(
    "SubscribeToScan",
    secondId,
  );

  // Simulate a late callback from the previous scan.
  act(() => {
    oldHandler({
      scanId: firstId,
      status: "Completed",
      errorMessage: null,
    });
  });

  expect(
    screen.getByText("Waiting for the scan to start..."),
  ).toBeInTheDocument();
  expect(screen.queryByText("Scan completed.")).not.toBeInTheDocument();
});

test("shows a readable error when the scan has failed", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";

  getScanStatus.mockResolvedValue({
    scanId,
    status: "Failed",
    errorMessage: "The scan exceeded the time limit.",
  });

  render(<ScanStatus scanId={scanId} />);

  // Show the scan error to the user.
  expect(await screen.findByRole("alert")).toHaveTextContent(
    "The scan exceeded the time limit.",
  );

  expect(screen.queryByText("Scan completed.")).not.toBeInTheDocument();
});

test("translates the timeout message when the report language changes", async () => {
  const scanId = "timeout-language";
  getScanStatus.mockResolvedValue({
    scanId, status: "Failed", errorMessage: "The scan exceeded the time limit.", elapsedSeconds: 60,
  });
  await changeReportLanguage("sv");
  render(<ScanStatus scanId={scanId} />);
  expect(await screen.findByRole("alert")).toHaveTextContent("Skanningen tog längre tid än tillåtet och avbröts.");
  expect(screen.getByRole("timer")).toHaveTextContent("1 min 00 s");
  await act(() => changeReportLanguage("en"));
  expect(screen.getByRole("alert")).toHaveTextContent("The scan exceeded the time limit.");
  expect(getScanStatus).toHaveBeenCalledTimes(1);
});

test.each(["sv", "en"])("shows the form-search phase in %s", async language => {
  await changeReportLanguage(language);
  getScanStatus.mockResolvedValue({ scanId: "form-progress", status: "Running",
    phase: "ScanningForms", revision: 3, elapsedSeconds: 20 });
  render(<ScanStatus scanId="form-progress" />);
  expect(await screen.findByText(language === "sv"
    ? "Letar efter formulär på webbplatsens sidor..."
    : "Looking for forms across the website...")).toBeVisible();
  expect(screen.queryByText(language === "sv"
    ? "Letar efter en länk till integritetspolicyn..."
    : "Looking for a privacy-policy link...")).not.toBeInTheDocument();
});

test("shows an error when the initial connection fails", async () => {
  // Simulate a failed connection attempt.
  connection.start.mockRejectedValue(
    new Error("Could not connect to scan updates."),
  );

  render(<ScanStatus scanId="11111111-1111-1111-1111-111111111111" />);

  expect(await screen.findByRole("alert")).toHaveTextContent(
    "Could not connect to scan updates.",
  );

  // Do not attempt a subscription when the connection failed.
  expect(connection.invoke).not.toHaveBeenCalled();
});

test("ignores live updates belonging to another scan", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";

  getScanStatus.mockResolvedValue({
    scanId,
    status: "Running",
    errorMessage: null,
  });

  render(<ScanStatus scanId={scanId} />);

  expect(await screen.findByText("Scanning...")).toBeInTheDocument();

  const handleStatusChanged = connection.on.mock.calls.find(
    ([eventName]) => eventName === "ScanStatusChanged",
  )[1];

  // Receive an update belonging to a different scan.
  act(() => {
    handleStatusChanged({
      scanId: "22222222-2222-2222-2222-222222222222",
      status: "Completed",
      errorMessage: null,
    });
  });

  // Keep displaying the current scan's status.
  expect(screen.getByText("Scanning...")).toBeInTheDocument();
  expect(screen.queryByText("Scan completed.")).not.toBeInTheDocument();
});

test("StrictMode leaves one active handler and cleans up both connections", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";
  const connections = [];

  // Track actual handler membership across StrictMode setup and cleanup.
  createScanHubConnection.mockImplementation(() => {
    const handlers = new Set();
    const client = {
      handlers,
      on: vi.fn((event, handler) => handlers.add(handler)),
      off: vi.fn((event, handler) => handlers.delete(handler)),
      onreconnecting: vi.fn(),
      onreconnected: vi.fn(),
      onclose: vi.fn(),
      start: vi.fn().mockResolvedValue(undefined),
      stop: vi.fn().mockResolvedValue(undefined),
      invoke: vi.fn().mockResolvedValue(undefined),
    };
    connections.push(client);
    return client;
  });

  getScanStatus.mockResolvedValue({
    scanId, status: "Running", errorMessage: null,
  });

  const { unmount } = render(
    <StrictMode><ScanStatus scanId={scanId} /></StrictMode>,
  );
  expect(await screen.findByText("Scanning...")).toBeInTheDocument();

  expect(connections).toHaveLength(2);
  const [discarded, active] = connections;
  expect(discarded.handlers.size).toBe(0);
  await waitFor(() => expect(discarded.stop).toHaveBeenCalledTimes(1));
  expect(discarded.invoke).not.toHaveBeenCalled();
  expect(active.handlers.size).toBe(1);
  expect(active.invoke).toHaveBeenCalledTimes(1);
  expect(getScanStatus).toHaveBeenCalledTimes(1);

  act(() => {
    for (const handler of active.handlers) {
      handler({ scanId, status: "Completed", errorMessage: null });
    }
  });
  expect(screen.getAllByText("Scan completed.")).toHaveLength(1);

  unmount();
  expect(active.handlers.size).toBe(0);
  await waitFor(() => expect(active.stop).toHaveBeenCalledTimes(1));
});

test("cancels a queued scan without requesting results", async () => {
  const scanId = "queued-scan";
  getScanStatus.mockResolvedValue({ scanId, status: "Queued" });
  cancelScan.mockResolvedValue({ scanId, status: "Cancelled", errorMessage: null });
  render(<ScanStatus scanId={scanId}><PrivacyPolicyResultLoader scanId={scanId} /></ScanStatus>);
  fireEvent.click(await screen.findByRole("button", { name: "Cancel scan" }));
  expect(await screen.findByText("Scan cancelled.")).toBeInTheDocument();
  expect(cancelScan).toHaveBeenCalledWith(scanId);
  expect(screen.queryByRole("button", { name: /cancel/i })).not.toBeInTheDocument();
  expect(getPrivacyPolicyResult).not.toHaveBeenCalled();
});

test("keeps cancellation pending until the worker confirms browser cleanup", async () => {
  const scanId = "running-scan";
  getScanStatus.mockResolvedValue({ scanId, status: "Running" });
  cancelScan.mockResolvedValue({ scanId, status: "Cancelling" });
  render(<ScanStatus scanId={scanId}><p>Results</p></ScanStatus>);
  fireEvent.click(await screen.findByRole("button", { name: "Cancel scan" }));
  expect(await screen.findByText("Cancelling scan...")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Cancelling..." })).toBeDisabled();
  const handler = connection.on.mock.calls.find(([name]) => name === "ScanStatusChanged")[1];
  act(() => handler({ scanId, status: "Running" }));
  expect(screen.getByText("Cancelling scan...")).toBeInTheDocument();
  act(() => handler({ scanId, status: "Cancelled" }));
  expect(screen.getByText("Scan cancelled.")).toBeInTheDocument();
  expect(screen.queryByText("Results")).not.toBeInTheDocument();
});

test("allows cancellation to be retried after an API error", async () => {
  const scanId = "retry-scan";
  getScanStatus.mockResolvedValue({ scanId, status: "Running" });
  cancelScan.mockRejectedValueOnce(new Error("Could not cancel the scan."))
    .mockResolvedValueOnce({ scanId, status: "Cancelled" });
  render(<ScanStatus scanId={scanId} />);
  fireEvent.click(await screen.findByRole("button", { name: "Cancel scan" }));
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not cancel the scan.");
  fireEvent.click(screen.getByRole("button", { name: "Cancel scan" }));
  expect(await screen.findByText("Scan cancelled.")).toBeInTheDocument();
});

test("a late cancellation response cannot overwrite a completed scan", async () => {
  const scanId = "completed-during-cancel";
  let finishRequest;
  getScanStatus.mockResolvedValue({ scanId, status: "Running" });
  cancelScan.mockReturnValue(new Promise(resolve => { finishRequest = resolve; }));
  render(<ScanStatus scanId={scanId}><p>Results</p></ScanStatus>);
  fireEvent.click(await screen.findByRole("button", { name: "Cancel scan" }));
  const handler = connection.on.mock.calls.find(([name]) => name === "ScanStatusChanged")[1];
  act(() => handler({ scanId, status: "Completed" }));
  await act(async () => finishRequest({ scanId, status: "Cancelling" }));
  expect(screen.getByText("Scan completed.")).toBeInTheDocument();
  expect(screen.getByText("Results")).toBeInTheDocument();
});

test("polls for cancellation confirmation if no live update arrives", async () => {
  const scanId = "cancel-without-live-update";
  getScanStatus.mockResolvedValueOnce({ scanId, status: "Running" })
    .mockResolvedValue({ scanId, status: "Cancelled" });
  cancelScan.mockResolvedValue({ scanId, status: "Cancelling" });
  render(<ScanStatus scanId={scanId} />);
  fireEvent.click(await screen.findByRole("button", { name: "Cancel scan" }));
  expect(await screen.findByText("Scan cancelled.", {}, { timeout: 3000 })).toBeInTheDocument();
});

test("shows live phases and ignores an older phase arriving afterwards", async () => {
  const scanId = "phase-order";
  getScanStatus.mockResolvedValue({ scanId, status: "Running", phase: "Baseline", revision: 1, elapsedSeconds: 0 });
  render(<ScanStatus scanId={scanId} />);
  expect(await screen.findByText("Inspecting cookies and network requests...")).toBeInTheDocument();
  const handler = connection.on.mock.calls.find(([name]) => name === "ScanStatusChanged")[1];
  act(() => handler({ scanId, status: "Running", phase: "Accept", revision: 3, elapsedSeconds: 15 }));
  act(() => handler({ scanId, status: "Running", phase: "Reject", revision: 2, elapsedSeconds: 10 }));
  expect(screen.getByText("Testing Accept...")).toBeInTheDocument();
  expect(screen.queryByText("Testing Reject...")).not.toBeInTheDocument();
  expect(screen.getByRole("timer")).toHaveTextContent("Elapsed: 15 s");
});

test("uses server elapsed time despite clock differences and freezes it after completion", async () => {
  vi.useFakeTimers();
  vi.setSystemTime(new Date("2030-01-01T00:00:00Z"));
  const scanId = "timed-scan";
  getScanStatus.mockResolvedValue({ scanId, status: "Running", phase: "Reject", revision: 1,
    startedAtUtc: "2026-10-26T10:00:00Z", elapsedSeconds: 23 });
  const view = render(<ScanStatus scanId={scanId} />);
  try {
    await act(async () => {});
    expect(screen.getByRole("timer")).toHaveTextContent("Elapsed: 23 s");
    await act(async () => { vi.advanceTimersByTime(2000); });
    expect(screen.getByRole("timer")).toHaveTextContent("Elapsed: 25 s");
    const handler = connection.on.mock.calls.find(([name]) => name === "ScanStatusChanged")[1];
    act(() => handler({ scanId, status: "Completed", phase: null, revision: 2, elapsedSeconds: 25.5 }));
    await act(async () => { vi.advanceTimersByTime(10000); });
    expect(screen.getByRole("timer")).toHaveTextContent("Duration: 25 s");
  } finally { view.unmount(); vi.useRealTimers(); }
});

test("refreshes a missed phase through the status endpoint", async () => {
  vi.useFakeTimers();
  const scanId = "missed-phase";
  getScanStatus.mockResolvedValueOnce({ scanId, status: "Running", phase: "Baseline", revision: 1, elapsedSeconds: 0 })
    .mockResolvedValue({ scanId, status: "Running", phase: "RetrievingPolicy", revision: 4, elapsedSeconds: 12 });
  const view = render(<ScanStatus scanId={scanId} />);
  try {
    await act(async () => {});
    expect(screen.getByText("Inspecting cookies and network requests...")).toBeInTheDocument();
    await act(async () => { await vi.advanceTimersByTimeAsync(3000); });
    expect(screen.getByText("Retrieving the privacy policy...")).toBeInTheDocument();
    expect(screen.getByRole("timer")).toHaveTextContent("Elapsed: 12 s");
  } finally { view.unmount(); vi.useRealTimers(); }
});

test("shows browser cleanup while cancelling and never renders completed results", async () => {
  const scanId = "cleanup-phase";
  getScanStatus.mockResolvedValue({ scanId, status: "Cancelling", phase: "ClosingBrowser", revision: 5, elapsedSeconds: 30 });
  render(<ScanStatus scanId={scanId}><p>Results</p></ScanStatus>);
  expect(await screen.findByText("Cancelling scan...")).toBeInTheDocument();
  expect(screen.getByText("Closing browser...")).toBeInTheDocument();
  expect(screen.getByRole("timer")).toHaveTextContent("Elapsed: 30 s");
  expect(screen.queryByText("Results")).not.toBeInTheDocument();
});

test("does not invent processing time for a scan still in the queue", async () => {
  getScanStatus.mockResolvedValue({ scanId: "queued", status: "Queued", phase: null, elapsedSeconds: null });
  render(<ScanStatus scanId="queued" />);
  expect(await screen.findByText("Waiting for the scan to start...")).toBeInTheDocument();
  expect(screen.queryByRole("timer")).not.toBeInTheDocument();
});

test("a delayed snapshot of the same phase cannot move the running timer backwards", async () => {
  const scanId = "delayed-clock";
  getScanStatus.mockResolvedValue({ scanId, status: "Running", phase: "Reject", revision: 3, elapsedSeconds: 25 });
  render(<ScanStatus scanId={scanId} />);
  expect(await screen.findByText("Testing Reject...")).toBeInTheDocument();
  const handler = connection.on.mock.calls.find(([name]) => name === "ScanStatusChanged")[1];
  act(() => handler({ scanId, status: "Running", phase: "Reject", revision: 3, elapsedSeconds: 10 }));
  expect(screen.getByRole("timer")).toHaveTextContent("Elapsed: 25 s");
});


test("shows the website access denial message from scan status", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";
  const errorMessage = "The website denied the scanner access (HTTP 403). Automated visits may be restricted.";
  getScanStatus.mockResolvedValue({ scanId, status: "Failed", errorMessage });

  render(<ScanStatus scanId={scanId} />);

  expect(await screen.findByRole("alert")).toHaveTextContent(errorMessage);
  expect(screen.queryByText("The scan could not be completed.")).not.toBeInTheDocument();
});
