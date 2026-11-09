import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getThirdPartyServices } from "../api/scanApi";
import ThirdPartyOverviewLoader from "./ThirdPartyOverviewLoader";

vi.mock("../api/scanApi");
beforeEach(() => vi.resetAllMocks());

const empty = { thirdPartyDomainCount: 0, knownServiceCount: 0, observations: [] };
const known = { thirdPartyDomainCount: 1, knownServiceCount: 1, observations: [{
  id: "saved", domain: "player.vimeo.com", consentState: "Accepted", observationCount: 1,
  requestCount: 3, serviceName: "Vimeo", serviceCategory: "Video",
}] };

test("loads saved evidence and keeps loading distinct from an empty result", async () => {
  let resolve;
  getThirdPartyServices.mockReturnValue(new Promise(done => { resolve = done; }));
  render(<ThirdPartyOverviewLoader scanId="one" />);
  expect(screen.getByRole("status")).toHaveTextContent("Loading third-party summary...");
  expect(screen.queryByText("0")).not.toBeInTheDocument();
  await act(async () => resolve(known));
  expect(screen.getByRole("heading", { name: "Vimeo" })).toBeInTheDocument();
  expect(getThirdPartyServices).toHaveBeenCalledWith("one", expect.any(AbortSignal));
});

test("a loaded empty array displays the empty measurement", async () => {
  getThirdPartyServices.mockResolvedValue(empty);
  render(<ThirdPartyOverviewLoader scanId="one" />);
  expect(await screen.findByText("No third-party domains were observed in the collected measurements.")).toBeInTheDocument();
});

test("a null summary remains unavailable rather than becoming zero domains", async () => {
  getThirdPartyServices.mockResolvedValue({ observations: null, thirdPartyDomainCount: null, knownServiceCount: null });
  render(<ThirdPartyOverviewLoader scanId="one" />);
  expect(await screen.findByText("No third-party summary is available for this scan.")).toBeInTheDocument();
  expect(screen.queryByText("0")).not.toBeInTheDocument();
});

test("an API failure is displayed rather than an empty measurement", async () => {
  getThirdPartyServices.mockRejectedValue(new Error("The scan could not be found."));
  render(<ThirdPartyOverviewLoader scanId="missing" />);
  expect(await screen.findByRole("alert")).toHaveTextContent("The scan could not be found.");
  expect(screen.queryByText("0")).not.toBeInTheDocument();
});

test.each([
  undefined,
  {},
  { observations: "invalid" },
  { observations: [] },
  { ...known, observations: [{ ...known.observations[0], requestCount: -1 }] },
])("malformed data is not presented as a valid summary: %j", async result => {
  getThirdPartyServices.mockResolvedValue(result);
  render(<ThirdPartyOverviewLoader scanId="one" />);
  expect(await screen.findByRole("alert")).toHaveTextContent("Could not load the third-party summary.");
  expect(screen.queryByText("No third-party domains were observed in the collected measurements.")).not.toBeInTheDocument();
});

test("ignores late results from earlier scans and aborts on unmount", async () => {
  let resolveFirst;
  getThirdPartyServices.mockReturnValueOnce(new Promise(done => { resolveFirst = done; })).mockResolvedValueOnce(empty);
  const { rerender, unmount } = render(<ThirdPartyOverviewLoader scanId="one" />);
  const firstSignal = getThirdPartyServices.mock.calls[0][1];
  rerender(<ThirdPartyOverviewLoader scanId="two" />);
  expect(firstSignal.aborted).toBe(true);
  expect(await screen.findByText("No third-party domains were observed in the collected measurements.")).toBeInTheDocument();
  await act(async () => resolveFirst(known));
  expect(screen.queryByRole("heading", { name: "Vimeo" })).not.toBeInTheDocument();
  const secondSignal = getThirdPartyServices.mock.calls[1][1];
  unmount();
  expect(secondSignal.aborted).toBe(true);
});

test("does not request results without a scan ID", () => {
  const { container } = render(<ThirdPartyOverviewLoader />);
  expect(container).toBeEmptyDOMElement();
  expect(getThirdPartyServices).not.toHaveBeenCalled();
});
