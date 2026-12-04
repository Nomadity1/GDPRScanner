import { afterEach, expect, test, vi } from "vitest";
import { cancelScan, getScanStatus, getPrivacyPolicyResult } from "./scanApi";

test.each([403, 404, 500])("status HTTP %s preserves the code without exposing the response body", async status => {
  const text = vi.fn().mockResolvedValue("<html>Internal server response</html>");
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status, text }));
  await expect(getScanStatus("scan-id")).rejects.toMatchObject({
    message: "Could not fetch scan status.", status,
  });
  expect(text).not.toHaveBeenCalled();
});

test("aborts a stalled status request and permits a later retry", async () => {
  vi.useFakeTimers();
  const fetchMock = vi.fn().mockImplementationOnce((url, { signal }) => new Promise((resolve, reject) => {
    signal.addEventListener("abort", () => reject(new DOMException("Aborted", "AbortError")));
  })).mockResolvedValue({ ok: true, json: async () => ({ status: "Completed" }) });
  vi.stubGlobal("fetch", fetchMock);
  try {
    const pending = expect(getScanStatus("scan/id")).rejects.toMatchObject({ name: "AbortError" });
    await vi.advanceTimersByTimeAsync(10000);
    await pending;
    expect(fetchMock.mock.calls[0][0]).toBe("https://localhost:7059/api/scans/scan%2Fid/status");
    expect(fetchMock.mock.calls[0][1].signal.aborted).toBe(true);
    await expect(getScanStatus("scan/id")).resolves.toEqual({ status: "Completed" });
    expect(vi.getTimerCount()).toBe(0);
  } finally { vi.useRealTimers(); }
});

// Restore the real fetch after each test.
afterEach(() => {
  vi.unstubAllGlobals();
});

test("fetches and returns the privacy-policy result", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";
  const controller = new AbortController();

  const expectedResult = {
    scanId,
    scannedUrl: "https://example.com",
    status: "Completed",
    policy: {
      detectionStatus: "Found",
      policyUrl: "https://example.com/privacy",
      retrievalStatus: "Succeeded",
    },
    errorMessage: null,
  };

  // Simulate a successful API response.
  const fetchMock = vi.fn().mockResolvedValue({
    ok: true,
    status: 200,
    json: async () => expectedResult,
  });

  vi.stubGlobal("fetch", fetchMock);

  const result = await getPrivacyPolicyResult(scanId, controller.signal);

  expect(fetchMock).toHaveBeenCalledWith(
    `https://localhost:7059/api/scans/${scanId}/privacy-policy`,
    { signal: controller.signal },
  );

  expect(result).toEqual(expectedResult);
});

test.each([
  [404, "The scan could not be found."],
  [500, "Could not load the privacy-policy result."],
])("handles HTTP %s", async (status, expectedMessage) => {
  // Simulate an unsuccessful API response.
  vi.stubGlobal(
    "fetch",
    vi.fn().mockResolvedValue({
      ok: false,
      status,
    }),
  );

  await expect(
    getPrivacyPolicyResult("11111111-1111-1111-1111-111111111111"),
  ).rejects.toThrow(expectedMessage);
});

test("returns scan metadata when the policy result is not available yet", async () => {
  const expectedResult = {
    scanId: "11111111-1111-1111-1111-111111111111",
    scannedUrl: "https://example.com",
    status: "Running",
    policy: null,
    errorMessage: null,
  };

  vi.stubGlobal(
    "fetch",
    vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => expectedResult,
    }),
  );

  const result = await getPrivacyPolicyResult(expectedResult.scanId);

  expect(result).toEqual(expectedResult);
  expect(result.policy).toBeNull();
});

test("cancels the backend job using POST and returns its current status", async () => {
  const snapshot = { scanId: "test-scan", status: "Cancelling" };
  const fetchMock = vi.fn().mockResolvedValue({ ok: true, json: async () => snapshot });
  vi.stubGlobal("fetch", fetchMock);
  expect(await cancelScan("test-scan")).toEqual(snapshot);
  expect(fetchMock).toHaveBeenCalledWith("https://localhost:7059/api/scans/test-scan/cancel", { method: "POST" });
});

test.each([404, 500])("reports cancellation HTTP error %s", async status => {
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status }));
  await expect(cancelScan("test-scan")).rejects.toThrow(status === 404
    ? "The scan could not be found." : "Could not cancel the scan. Please try again.");
});
