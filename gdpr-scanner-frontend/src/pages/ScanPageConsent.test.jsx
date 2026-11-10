import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { startScan, getScanStatus, getPrivacyPolicyResult, getConsentResult, getRejectResult, getCookieObservations, getNetworkObservations, getConsentComparisonFindings, getThirdPartyServices, getAcceptResult, getCookieInformation } from "../api/scanApi";
import { createScanHubConnection } from "../api/signalRClient";
import ScanPage from "./ScanPage";

vi.mock("../api/scanApi");
vi.mock("../api/signalRClient");

test("loads consent evidence on the scan page only after completion", async () => {
  const scanId = "completed-scan";
  const connection = {
    on: vi.fn(), off: vi.fn(), onreconnecting: vi.fn(), onreconnected: vi.fn(), onclose: vi.fn(),
    start: vi.fn().mockResolvedValue(), stop: vi.fn().mockResolvedValue(), invoke: vi.fn().mockResolvedValue(),
  };
  createScanHubConnection.mockReturnValue(connection);
  startScan.mockResolvedValue({ scanId });
  getScanStatus.mockResolvedValue({ scanId, status: "Running" });
  getRejectResult.mockResolvedValue({ reject: { status: "Completed", cookies: [], networkRequests: [], comparison: { addedCookies: [], removedCookies: [], remainingCookies: [], addedRequests: [], removedRequests: [], remainingRequests: [] } } });
  getPrivacyPolicyResult.mockResolvedValue({ status: "Completed", policy: null, findings: [] });
  getCookieObservations.mockResolvedValue({ observations: [{ id: "cookie", name: "session-cookie", domain: "example.com", consentState: "BeforeConsent" }] });
  getNetworkObservations.mockResolvedValue({ observations: [{ id: "request", domain: "cdn.example.com", resourceType: "script", consentState: "BeforeConsent" }] });
  getConsentResult.mockResolvedValue({ consent: { detectionStatus: "Detected", acceptControlDetected: true, rejectControlDetected: false } });
  getConsentComparisonFindings.mockResolvedValue([]);
  getCookieInformation.mockResolvedValue({
    cookieInformation: {
      detectionStatus: "Found",
      informationUrl: "https://example.com/cookies",
      matchedLinkText: "Om kakor",
    },
  });
  getAcceptResult.mockResolvedValue({ accept: { status: "ControlMissing" } });
  getThirdPartyServices.mockResolvedValue({ thirdPartyDomainCount: 1, knownServiceCount: 1, observations: [{
    id: "third-party", domain: "player.vimeo.com", consentState: "BeforeConsent", observationCount: 1,
    requestCount: 1, serviceName: "Vimeo", serviceCategory: "Video",
  }] });

  render(<ScanPage />);
  fireEvent.change(screen.getByLabelText("Website address"), { target: { value: "https://example.com" } });
  fireEvent.click(screen.getByRole("button", { name: "Start scan" }));
  expect(await screen.findByText("Scanning...")).toBeInTheDocument();
  expect(getConsentResult).not.toHaveBeenCalled();
  expect(getRejectResult).not.toHaveBeenCalled();
  expect(getCookieObservations).not.toHaveBeenCalled();
  expect(getNetworkObservations).not.toHaveBeenCalled();
  expect(getThirdPartyServices).not.toHaveBeenCalled();
  expect(getCookieInformation).not.toHaveBeenCalled();

  const handler = connection.on.mock.calls.find(([event]) => event === "ScanStatusChanged")[1];
  await act(async () => handler({ scanId, status: "Completed", errorMessage: null }));

  const cookieInformation = await screen.findByRole("region", { name: "Cookie information" });
  const cookieLink = await within(cookieInformation).findByRole("link", { name: "Om kakor" });
  expect(cookieLink).toHaveAttribute("href", "https://example.com/cookies");
  expect(within(cookieInformation).getByText("https://example.com/cookies")).toBeInTheDocument();
  expect(cookieInformation.closest('[aria-label="Privacy policy results"]')).toBeNull();
  expect(getCookieInformation).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(await screen.findByRole("region", { name: "Cookie consent result" })).toBeInTheDocument();
  expect(screen.getByText("A cookie or consent banner was detected.")).toBeInTheDocument();
  expect(getConsentResult).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getRejectResult).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(await screen.findByRole("region", { name: "Reject comparison" })).toBeInTheDocument();
  expect(await screen.findByText("session-cookie")).toBeInTheDocument();
  expect(await screen.findByText("cdn.example.com")).toBeInTheDocument();
  expect(getCookieObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getNetworkObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getConsentComparisonFindings).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(await screen.findByRole("heading", { name: "Vimeo" })).toBeInTheDocument();
  expect(getThirdPartyServices).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));

});
