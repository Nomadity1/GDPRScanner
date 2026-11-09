import { afterEach, expect, test, vi } from "vitest";
import { getThirdPartyServices } from "./scanApi";

afterEach(() => vi.unstubAllGlobals());

test("reads the saved summary using an encoded scan ID and passes the abort signal", async () => {
  const expected = { observations: [], thirdPartyDomainCount: 0, knownServiceCount: 0 };
  const controller = new AbortController();
  const fetchMock = vi.fn().mockResolvedValue({ ok: true, json: async () => expected });
  vi.stubGlobal("fetch", fetchMock);

  expect(await getThirdPartyServices("scan/id", controller.signal)).toEqual(expected);
  expect(fetchMock).toHaveBeenCalledExactlyOnceWith(
    "https://localhost:7059/api/scans/scan%2Fid/third-parties", { signal: controller.signal });
});

test.each([
  [404, "The scan could not be found."],
  [500, "Could not load the third-party summary."],
])("reports HTTP %s without inventing a result", async (status, message) => {
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status }));
  await expect(getThirdPartyServices("one")).rejects.toThrow(message);
});

test("preserves a null summary returned for an existing scan", async () => {
  const result = { observations: null, thirdPartyDomainCount: null, knownServiceCount: null };
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: true, json: async () => result }));
  expect(await getThirdPartyServices("one")).toEqual(result);
});
