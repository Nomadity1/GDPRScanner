import { afterEach, expect, test, vi } from "vitest";
import { getRejectResult } from "./scanApi";

afterEach(() => vi.unstubAllGlobals());

test("loads stored Reject evidence and forwards the cancellation signal", async () => {
  const controller = new AbortController();
  const expected = { reject: { status: "ControlMissing", comparison: null } };
  const fetch = vi.fn().mockResolvedValue({ ok: true, json: async () => expected });
  vi.stubGlobal("fetch", fetch);
  expect(await getRejectResult("scan/one", controller.signal)).toEqual(expected);
  expect(fetch).toHaveBeenCalledWith(`${import.meta.env.VITE_API_BASE_URL}/scans/scan%2Fone/reject`, { signal: controller.signal });
});

test.each([[404, "The scan could not be found."], [500, "Could not load the Reject result."]])(
  "reports HTTP %s", async (status, message) => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status }));
    await expect(getRejectResult("scan")).rejects.toThrow(message);
  },
);
