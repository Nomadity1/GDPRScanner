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
  const baselineCookie = { id: "cookie", name: "session-cookie", domain: "example.com", consentState: "BeforeConsent", partyType: "FirstParty", path: "/account", expiresAtUtc: null, secure: false, httpOnly: true, sameSite: "Lax" };
  const rejectedCookie = { ...baselineCookie, id: "rejected", consentState: "Rejected" };
  const newRejectedCookie = { ...rejectedCookie, id: "new-rejected", name: "consent-choice" };
  getRejectResult.mockResolvedValue({ reject: {
    status: "Completed",
    cookies: [rejectedCookie, newRejectedCookie],
    networkRequests: [],
    comparison: { addedCookies: [newRejectedCookie], remainingCookies: [rejectedCookie] },
  } });
  getPrivacyPolicyResult.mockResolvedValue({ status: "Completed", policy: null, findings: [] });
  getCookieObservations.mockResolvedValue({ observations: [baselineCookie] });
  getNetworkObservations.mockResolvedValue({ observations: [{ id: "request", domain: "cdn.example.com", resourceType: "script", requestUrl: "https://cdn.example.com/script.js", partyType: "ThirdParty", occurrenceCount: 3 }] });
  getConsentResult.mockResolvedValue({ consent: { detectionStatus: "Detected", acceptControlDetected: true, rejectControlDetected: false } });
  getConsentComparisonFindings.mockResolvedValue([{
    ruleId: "CONSENT-COOKIE-002",
    title: "Cookies observed only after consent acceptance",
    description: "One cookie was observed only after Accept.",
    type: "Observed",
    supportingObservationIds: [],
  }]);
  getCookieInformation.mockResolvedValue({
    cookieInformation: {
      detectionStatus: "Found",
      informationUrl: "https://example.com/cookies",
      matchedLinkText: "Om kakor",
    },
  });
  const acceptedCookies = ["preferences", "consent-choice", "session-cookie"].map((name, index) => ({
    id: "accepted-" + index, name, domain: "example.com", consentState: "Accepted",
  }));
  getAcceptResult.mockResolvedValue({ accept: {
    status: "Completed",
    cookies: acceptedCookies,
    comparison: { addedCookies: acceptedCookies.slice(0, 2) },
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

  const region = await screen.findByRole("region", { name: "Cookies and external services" });
  const tracking = within(region);
  const cookieLink = await tracking.findByRole("link", { name: "Open cookie information" });
  expect(cookieLink).toHaveAttribute("href", "https://example.com/cookies");
  expect(region.closest('[aria-label="Privacy policy results"]')).toBeNull();
  expect(getCookieInformation).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));

  const table = within(await tracking.findByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(table.getByRole("rowheader", { name: "Before the visitor chose" }).nextElementSibling).toHaveTextContent(/^1$/);
  expect(table.getByRole("rowheader", { name: "After the visitor said no" }).nextElementSibling).toHaveTextContent(/^2$/);
  expect(table.getByRole("rowheader", { name: "After the visitor said yes" }).nextElementSibling).toHaveTextContent(/^3$/);
  expect(tracking.getByText(/The scanner saw 1 cookie both before and after “No”, and 1 cookie only after “No”/)).toBeVisible();
  expect(tracking.getByText(/observed requests to 1 external domain/)).toBeVisible();
  expect(tracking.getByText(/The scanner saw 2 cookies after “Yes” that it did not see before the choice/)).toBeVisible();
  expect(tracking.getByText("Cookies observed only after consent acceptance")).not.toBeVisible();

  for (const label of ["View cookies", "View external services", "View network requests and comparisons"]) {
    expect(tracking.getByText(label).closest("details")).not.toHaveAttribute("open");
  }

  fireEvent.click(tracking.getByText("View cookies"));
  const before = within(tracking.getByRole("region", { name: "Before the visitor chose" }));
  const cookieSummary = before.getByText("session-cookie").closest("summary");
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

  const accepted = within(tracking.getByRole("region", { name: "After the visitor said yes" }));
  const acceptedCookie = accepted.getByText("preferences").closest("summary");
  expect(acceptedCookie).toBeVisible();
  expect(acceptedCookie).toHaveTextContent("Accepted");

  fireEvent.click(tracking.getByText("View network requests and comparisons"));
  expect(await tracking.findByRole("region", { name: "Cookie consent result" })).toBeVisible();
  expect(await tracking.findByRole("region", { name: "Reject comparison" })).toBeVisible();
  expect(tracking.getByText(/This count compares “Yes” with both/)).toBeVisible();
  expect(getConsentResult).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getRejectResult).toHaveBeenCalledExactlyOnceWith(scanId, expect.any(AbortSignal));
  expect(getAcceptResult).toHaveBeenCalledExactlyOnceWith(scanId, expect.any(AbortSignal));
  fireEvent.click(await tracking.findByText("View all network requests (3)"));
  expect(tracking.getByText("cdn.example.com")).toBeVisible();
  expect(tracking.getByText("https://cdn.example.com/script.js")).toBeVisible();
  expect(tracking.getByText("Consent state unknown")).toBeVisible();
  expect(getCookieObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getNetworkObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getConsentComparisonFindings).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  fireEvent.click(tracking.getByText("View external services"));
  const externalServices = within(await tracking.findByRole("region", { name: "Third-party overview" }));
  expect(await externalServices.findByRole("heading", { name: "Vimeo" })).toBeInTheDocument();
  expect(externalServices.getByText("Third-party domains").nextElementSibling).toHaveTextContent("1");
  expect(getThirdPartyServices).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));

});
