import { afterEach, expect, test, vi } from "vitest";
import { getConsentResult } from "./scanApi";

afterEach(() => vi.unstubAllGlobals());

test("requests the consent endpoint and forwards the cancellation signal", async () => {
  const controller = new AbortController();
  const result = { scanId: "scan/one", status: "Completed", consent: { detectionStatus: "Detected" } };
  const fetch = vi.fn().mockResolvedValue({ ok: true, json: async () => result });
  vi.stubGlobal("fetch", fetch);
  expect(await getConsentResult(result.scanId, controller.signal)).toEqual(result);
  expect(fetch).toHaveBeenCalledWith(
    `${import.meta.env.VITE_API_BASE_URL}/scans/scan%2Fone/consent`,
    { signal: controller.signal },
  );
});

test.each([[404, "The scan could not be found."], [500, "Could not load the consent result."]])(
  "reports HTTP %s", async (status, message) => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status }));
    await expect(getConsentResult("scan")).rejects.toThrow(message);
  },
);
