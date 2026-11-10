import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { startScan, getScanStatus, getPrivacyPolicyResult, getConsentResult, getRejectResult, getCookieObservations, getNetworkObservations, getConsentComparisonFindings, getThirdPartyServices, getAcceptResult, getCookieInformation } from "../api/scanApi";
import { createScanHubConnection } from "../api/signalRClient";
import ScanPage from "./ScanPage";

vi.mock("../api/scanApi");
vi.mock("../api/signalRClient");

test("groups cookies, network requests and third-party services after scan completion", async () => {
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
  getCookieObservations.mockResolvedValue({ observations: [{ id: "cookie", name: "session-cookie", domain: "example.com", consentState: "BeforeConsent", partyType: "FirstParty", path: "/account", expiresAtUtc: null, secure: false, httpOnly: true, sameSite: "Lax" }] });
  getNetworkObservations.mockResolvedValue({ observations: [{ id: "request", domain: "cdn.example.com", resourceType: "script", requestUrl: "https://cdn.example.com/script.js", partyType: "ThirdParty", occurrenceCount: 3 }] });
  getConsentResult.mockResolvedValue({ consent: { detectionStatus: "Detected", acceptControlDetected: true, rejectControlDetected: false } });
  getConsentComparisonFindings.mockResolvedValue([]);
  getCookieInformation.mockResolvedValue({
    cookieInformation: {
      detectionStatus: "Found",
      informationUrl: "https://example.com/cookies",
      matchedLinkText: "Om kakor",
    },
  });
  getAcceptResult.mockResolvedValue({ accept: {
    status: "Completed",
    cookies: [{ id: "accepted", name: "preferences", domain: "example.com", consentState: "Accepted" }],
  } });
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
  const tracking = within(screen.getByRole("region", { name: "Tracking overview" }));
  const cookieSummary = (await tracking.findByText("session-cookie")).closest("summary");
  expect(cookieSummary).toHaveTextContent("Before consent");
  const cookieDetails = within(cookieSummary.parentElement);
  expect(cookieDetails.getByText("/account")).not.toBeVisible();
  fireEvent.click(cookieSummary);
  expect(cookieDetails.getByText("/account")).toBeVisible();
  expect(cookieDetails.getByText("Session cookie")).toBeVisible();
  expect(cookieDetails.getByText("First party")).toBeVisible();
  expect(cookieDetails.getByText("Secure").nextElementSibling).toHaveTextContent("No");
  expect(cookieDetails.getByText("HttpOnly").nextElementSibling).toHaveTextContent("Yes");
  expect(cookieDetails.getByText("Lax")).toBeVisible();

  fireEvent.click(await tracking.findByText("View cookies after Accept (1)"));
  const acceptedCookie = tracking.getByText("preferences").closest("summary");
  expect(acceptedCookie).toBeVisible();
  expect(acceptedCookie).toHaveTextContent("Accepted");

  fireEvent.click(await tracking.findByText("View all network requests (3)"));
  expect(tracking.getByText("cdn.example.com")).toBeVisible();
  expect(tracking.getByText("https://cdn.example.com/script.js")).toBeVisible();
  expect(tracking.getByText("Consent state unknown")).toBeVisible();
  expect(getCookieObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getNetworkObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getConsentComparisonFindings).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  const externalServices = within(await tracking.findByRole("region", { name: "Third-party overview" }));
  expect(await externalServices.findByRole("heading", { name: "Vimeo" })).toBeInTheDocument();
  expect(externalServices.getByText("Third-party domains").nextElementSibling).toHaveTextContent("1");
  expect(getThirdPartyServices).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));

});
