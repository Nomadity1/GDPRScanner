import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { startScan, getScanStatus, getPrivacyPolicyResult, getConsentResult, getRejectResult, getCookieObservations, getNetworkObservations, getConsentComparisonFindings, getThirdPartyServices, getAcceptResult, getCookieInformation, getFormObservations } from "../api/scanApi";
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
  const rejectedCookie = { ...baselineCookie, id: "rejected", consentState: "Rejected",
    assessment: {
      purpose: "unknown", kind: "manualReview", label: "Possible purpose · Manual review",
      reason: "The registry suggests a purpose.",
      catalogHint: { service: "Example provider", category: "Functional", domainMatched: false, sourceUrl: "https://github.com/jkwakman/Open-Cookie-Database" },
    } };
  const newRejectedCookie = { ...rejectedCookie, id: "new-rejected", name: "wp_consent_statistics",
    assessment: {
      purpose: "consentManagement", kind: "savesChoice", label: "Likely consent preference",
      consentCategory: "statistics", sourceUrl: "https://wordpress.org/plugins/wp-consent-api/",
      reason: "The name matches a WP Consent API cookie, and it belongs to this website’s domain. The scanner observed it after the visitor chose.",
    } };
  const analyticsCookie = { ...rejectedCookie, id: "analytics", name: "_ga",
    assessment: { purpose: "analytics", kind: "possibleIssue", label: "Possible issue" } };
  const unknownCookie = { ...rejectedCookie, id: "unknown", name: "gdpr_scanner_fixture_unregistered_37",
    assessment: { purpose: "unknown", kind: "manualReview", label: "Purpose unknown · Manual review" } };
  getRejectResult.mockResolvedValue({ reject: {
    status: "Completed",
    cookies: [rejectedCookie, newRejectedCookie, analyticsCookie, unknownCookie],
    networkRequests: [{
      id: "analytics-request", domain: "www.google-analytics.com", resourceType: "fetch",
      requestUrl: "https://www.google-analytics.com/g/collect", consentState: "Rejected", partyType: "ThirdParty", occurrenceCount: 2,
      assessment: { kind: "analytics", reason: "Legacy explanation." },
    }],
    comparison: { addedCookies: [newRejectedCookie, analyticsCookie, unknownCookie], remainingCookies: [rejectedCookie] },
  } });
  getPrivacyPolicyResult.mockResolvedValue({ status: "Completed", policy: null, findings: [
    { id: "policy-review", ruleId: "PRIVACY_POLICY_NOT_FOUND", type: "Observed" },
  ] });
  getFormObservations.mockResolvedValue({
    observations: [{ formId: "contact", pageUrl: "https://example.com/contact", fieldObservations: [] }],
    findings: [{ id: "form-detected", ruleId: "FORM-001", type: "Observed" }],
  });
  getCookieObservations.mockResolvedValue({ observations: [baselineCookie] });
  getNetworkObservations.mockResolvedValue({ observations: [
    { id: "request", domain: "cdn.example.com", resourceType: "script", requestUrl: "https://cdn.example.com/script.js", partyType: "ThirdParty", occurrenceCount: 3,
      assessment: { kind: "unknown", label: "Purpose unknown · Manual review", path: "/script.js", reasonCode: "insufficientEvidence", reason: "Purpose could not be identified.", reviewFirst: false } },
    { id: "analytics-before", domain: "www.google-analytics.com", resourceType: "fetch", requestUrl: "https://www.google-analytics.com/g/collect?private=example", partyType: "ThirdParty",
      assessment: { kind: "analytics", label: "Likely analytics", path: "/g/collect", reasonCode: "googleAnalyticsCollection", reason: "Matches an Analytics collection endpoint.", reviewFirst: true } },
  ] });
  getConsentResult.mockResolvedValue({ consent: {
    detectionStatus: "Detected", acceptControlDetected: true, rejectControlDetected: true,
    settingsControlDetected: false, passiveConsentWordingDetected: false, sourcePageUrl: "https://example.com/",
  } });
  getConsentComparisonFindings.mockResolvedValue([{
    ruleId: "CONSENT-COOKIE-002",
    title: "Cookies observed only after consent acceptance",
    description: "One cookie was observed only after Accept.",
    type: "Observed",
    supportingObservationIds: ["accepted-1"],
  }]);
  getCookieInformation.mockResolvedValue({
    cookieInformation: {
      detectionStatus: "Found",
      informationUrl: "https://example.com/cookies",
      matchedLinkText: "Om kakor",
    },
  });
  const acceptedCookies = ["session-cookie", "preferences", "consent-choice"].map((name, index) => ({
    id: "accepted-" + index, name, domain: "example.com", consentState: "Accepted",
    assessment: name === "preferences" ? { kind: "observed", label: "Likely used for analytics" } : null,
  }));
  getAcceptResult.mockResolvedValue({ accept: {
    status: "Completed",
    cookies: acceptedCookies,
    networkRequests: [{
      id: "vimeo-request", domain: "player.vimeo.com", resourceType: "fetch",
      requestUrl: "https://player.vimeo.com/video/123", consentState: "Accepted", partyType: "ThirdParty",
    }],
    comparison: { addedCookies: acceptedCookies.slice(1) },
  } });
  getThirdPartyServices.mockResolvedValue({ thirdPartyDomainCount: 3, knownServiceCount: 2, observations: [
    { id: "analytics-first", domain: "www.google-analytics.com", consentState: "BeforeConsent", observationCount: 1,
      requestCount: 1, serviceName: "Google Analytics", serviceCategory: "Analytics" },
    { id: "analytics-other-host", domain: "region1.google-analytics.com", consentState: "BeforeConsent", observationCount: 1,
      requestCount: 1, serviceName: "Google Analytics", serviceCategory: "Analytics" },
    { id: "vimeo", domain: "player.vimeo.com", consentState: "Accepted", observationCount: 1,
      requestCount: 1, serviceName: "Vimeo", serviceCategory: "Video" },
  ] });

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
  const formsRegion = screen.getByRole("region", { name: "Forms" });
  const forms = within(formsRegion);
  expect(forms.getByRole("button", { name: "About forms" }).closest("header"))
    .toContainElement(forms.getByRole("heading", { name: "Forms" }));
  const policy = within(await screen.findByRole("region", { name: "Privacy policy", exact: true }));
  expect(await forms.findByRole("button", { name: "Form 1" })).toBeVisible();
  expect(forms.getByRole("button", { name: "Show Forms found (1)" })).toBeVisible();
  expect(policy.queryByText("Forms detected")).not.toBeInTheDocument();
  expect(policy.getByRole("heading", { name: "Privacy policy link not detected" })).toBeVisible();
  expect(forms.queryByRole("heading", { name: "Privacy policy link not detected" })).not.toBeInTheDocument();
  expect(formsRegion.parentElement).toBe(region.parentElement);
  expect(getPrivacyPolicyResult).toHaveBeenCalledTimes(1);
  const cookieLink = await tracking.findByRole("link", { name: "Open cookie information" });
  expect(cookieLink).toHaveAttribute("href", "https://example.com/cookies");
  expect(region.closest('[aria-label="Privacy policy"]')).toBeNull();
  expect(getCookieInformation).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));

  const table = within(await tracking.findByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(table.getByRole("rowheader", { name: "Before the choice" }).nextElementSibling).toHaveTextContent(/^1$/);
  expect(table.getByRole("rowheader", { name: "After No" }).nextElementSibling).toHaveTextContent(/^4$/);
  expect(table.getByRole("rowheader", { name: "After Yes" }).nextElementSibling).toHaveTextContent(/^3$/);
  const review = within(table.getByRole("row", { name: /After No/ }));
  expect(review.getAllByRole("cell")[0]).toHaveTextContent(/^4$/);
  expect(review.getByText("3 new cookies compared with before the choice")).toBeVisible();
  expect(tracking.queryByText("After “No”, the scanner saw 3 new cookies compared with the measurement before the choice.")).not.toBeInTheDocument();
  expect(review.getAllByRole("button").map(button => button.querySelector("strong")?.textContent)).toEqual(["1", "1", "2"]);
  expect(review.getByText("likely saves the visitor’s choice")).toBeVisible();
  expect(review.getByText("is likely analytics/marketing")).toBeVisible();
  expect(review.getByText("need review")).toBeVisible();
  expect(review.getAllByRole("cell")[0].querySelector("button")).toBeNull();
  expect(tracking.queryByText("2 likely analytics or advertising requests after “No”.")).not.toBeInTheDocument();
  const yesRow = within(table.getByRole("row", { name: /After Yes/ }));
  expect(yesRow.getAllByRole("cell")[0]).toHaveTextContent(/^3$/);
  expect(yesRow.getByText("2 new cookies compared with before the choice")).toBeVisible();
  expect(tracking.queryByText("After “Yes”, the scanner saw 2 new cookies compared with the measurement before the choice.")).not.toBeInTheDocument();
  const external = within(tracking.getByRole("region", { name: "External connections" }));
  expect(await external.findByRole("button", { name: "Show All external domains (4)" })).toHaveTextContent("4");
  expect(external.getByRole("button", { name: "Show Identified services (2)" })).toHaveTextContent("2");
  expect(external.getByRole("button", { name: "Show Review first (1)" })).toHaveAttribute("aria-pressed", "false");
  fireEvent.click(external.getByRole("button", { name: "Show Review first (1)" }));
  const reviewSection = within(external.getByRole("region", { name: "Review first" }));
  expect(reviewSection.getByRole("heading", { name: "Google Analytics" })).toBeVisible();
  const analyticsCard = reviewSection.getByRole("heading", { name: "Google Analytics" }).closest("article");
  const observedPhases = within(analyticsCard.querySelector(".external-stages"));
  expect(observedPhases.getAllByRole("listitem").map(item => item.textContent)).toEqual(["Before the choice", "After No"]);
  expect(reviewSection.getByText("Likely analytics")).toBeVisible();

  const analyticsSummary = reviewSection.getByText("www.google-analytics.com").closest("summary");
  expect(within(analyticsSummary).getByText("/g/collect")).toBeVisible();
  const analytics = within(analyticsSummary.closest("details"));
  expect(analytics.getByDisplayValue(/private=example/)).not.toBeVisible();
  fireEvent.click(analyticsSummary);
  fireEvent.click(analytics.getByText("View individual requests (3)"));
  for (const path of analytics.getAllByText("/g/collect", { selector: ".network-request summary code" })) {
    fireEvent.click(path.closest("summary"));
  }
  expect(analytics.getByText("The host and path match a Google Analytics collection endpoint.")).toBeVisible();
  expect(analytics.getByDisplayValue(/private=example/)).not.toBeVisible();

  expect(analytics.getByText("Legacy explanation.")).toHaveAttribute("lang", "en");
  fireEvent.click(external.getByRole("button", { name: "Show Other external domains (2)" }));
  const otherExternal = within(external.getByRole("region", { name: "Other external domains" }));
  expect(otherExternal.queryByText("www.google-analytics.com")).not.toBeInTheDocument();
  const cdnSummary = otherExternal.getByText("cdn.example.com").closest("summary");
  expect(within(cdnSummary).getByText("3 requests")).toBeVisible();
  const cdn = within(cdnSummary.closest("details"));
  expect(cdn.getByText("Script · 3")).not.toBeVisible();
  fireEvent.click(cdnSummary);
  expect(cdn.getByText("Service not classified")).toBeVisible();
  expect(cdn.getByText("Script · 3")).toBeVisible();
  expect(cdn.getByText("/script.js")).not.toBeVisible();
  fireEvent.click(cdn.getByText("View individual requests (3)"));
  fireEvent.click(cdn.getByText("/script.js").closest("summary"));
  expect(cdn.getByDisplayValue("https://cdn.example.com/script.js")).not.toBeVisible();
  fireEvent.click(cdn.getByText("Full URL"));
  expect(cdn.getByDisplayValue("https://cdn.example.com/script.js")).toBeVisible();
  expect(cdn.getByRole("button", { name: "Copy full URL" })).toBeVisible();

  fireEvent.click(otherExternal.getByText("Vimeo").closest("summary"));
  expect(otherExternal.getByText("The scanner saw requests to Vimeo only after “Yes” in this scan.")).toBeVisible();
  expect(await tracking.findByRole("article", { name: "Only after Yes" })).toBeVisible();

  expect(tracking.queryByText("View cookies")).not.toBeInTheDocument();
  const technicalDetails = tracking.getByText("Technical details").closest("details");
  expect(technicalDetails).not.toHaveAttribute("open");
  const bannerRegion = await tracking.findByRole("region", { name: "Cookie banner" });
  const banner = within(bannerRegion);
  const cookieCard = tracking.getByRole("region", { name: "Cookies", exact: true });
  const externalCard = tracking.getByRole("region", { name: "External connections", exact: true });
  expect(cookieCard).toContainElement(tracking.getByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(externalCard).toContainElement(technicalDetails);
  expect(cookieCard).not.toContainElement(technicalDetails);
  expect(cookieCard).not.toContainElement(externalCard);
  expect(bannerRegion.parentElement).toBe(cookieCard.parentElement);
  expect(externalCard.parentElement).toBe(cookieCard.parentElement);
  expect(bannerRegion).toBeVisible();
  expect(bannerRegion.compareDocumentPosition(cookieCard) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  const bannerTable = within(banner.getByRole("table", { name: "Cookie banner" }));
  expect(bannerTable.getByRole("columnheader", { name: "Check" })).toBeVisible();
  expect(bannerTable.getByRole("columnheader", { name: "Status" })).toBeVisible();
  expect(bannerTable.getAllByRole("rowheader")).toHaveLength(5);
  expect(within(bannerTable.getByRole("row", { name: /Option to accept/ })).getByText("Found")).toBeVisible();
  expect(within(bannerTable.getByRole("row", { name: /Option to reject/ })).getByText("Found")).toBeVisible();
  expect(within(bannerTable.getByRole("row", { name: /Option to change cookie settings/ })).getByText("Not found")).toBeVisible();
  expect(within(bannerTable.getByRole("row", { name: /Banner text suggests consent/ })).getByText("No such wording found")).toBeVisible();
  expect(banner.getByText("Checked page: https://example.com/")).toBeVisible();
  expect(technicalDetails).not.toContainElement(bannerRegion);

  const beforeCell = within(table.getByRole("rowheader", { name: "Before the choice" }).nextElementSibling);
  const beforeCount = within(table.getByRole("row", { name: /Before the choice/ })).getByRole("button", { name: /Cookies that need review/ });
  fireEvent.click(beforeCount);
  const beforeList = within(tracking.getByRole("region", { name: "Cookies for selected measurement" }));
  const cookieSummary = beforeList.getByText("session-cookie").closest("summary");
  expect(cookieSummary).toBeVisible();
  expect(cookieSummary).toHaveTextContent("Before consent");
  const cookieDetails = within(cookieSummary.parentElement);
  expect(cookieDetails.getByText("/account")).not.toBeVisible();
  fireEvent.click(cookieSummary);
  expect(cookieDetails.getByText("/account")).not.toBeVisible();
  fireEvent.click(cookieDetails.getByText("Show technical details", { selector: "summary" }));
  expect(cookieDetails.getByText("/account")).toBeVisible();
  expect(cookieDetails.getByText("Session cookie")).toBeVisible();
  expect(cookieDetails.getByText("First party")).toBeVisible();
  expect(cookieDetails.getByText("Secure").nextElementSibling).toHaveTextContent("No");
  expect(cookieDetails.getByText("HttpOnly").nextElementSibling).toHaveTextContent("Yes");
  expect(cookieDetails.getByText("Lax")).toBeVisible();

  const rejectedRow = within(table.getByRole("row", { name: /After No/ }));
  fireEvent.click(rejectedRow.getByRole("button", { name: /Cookies likely to save/ }));
  const choiceList = within(tracking.getByRole("region", { name: "Cookies for selected measurement" }));
  const consentCookie = choiceList.getByText("wp_consent_statistics").closest("summary");
  expect(consentCookie).not.toHaveTextContent("Likely consent preference");
  expect(choiceList.getByRole("heading", { name: "Cookies likely to save the visitor’s choice (1)" })).toBeVisible();
  expect(choiceList.queryByText("_ga")).not.toBeInTheDocument();
  expect(choiceList.queryByText(unknownCookie.name)).not.toBeInTheDocument();
  fireEvent.click(consentCookie);
  const preferenceDetails = within(consentCookie.parentElement);
  expect(preferenceDetails.getByText(/name matches a WP Consent API cookie/)).toBeVisible();
  expect(preferenceDetails.getByText("Likely purpose").nextElementSibling)
    .toHaveTextContent("Remembers the visitor’s consent setting for the Statistics category");
  expect(preferenceDetails.getByRole("link", { name: "Provider documentation" }))
    .toHaveAttribute("href", "https://wordpress.org/plugins/wp-consent-api/");

  fireEvent.click(rejectedRow.getByRole("button", { name: /Cookies likely used for analytics/ }));
  const trackingCookies = within(tracking.getByRole("region", { name: "Cookies for selected measurement" }));
  expect(trackingCookies.getByText("_ga").closest("summary")).toHaveTextContent("Possible issue");
  expect(trackingCookies.queryByText("wp_consent_statistics")).not.toBeInTheDocument();

  fireEvent.click(rejectedRow.getByRole("button", { name: /Cookies that need review/ }));
  const rejected = within(tracking.getByRole("region", { name: "Cookies for selected measurement" }));
  expect(rejected.getByText(unknownCookie.name).closest("summary")).toHaveTextContent("Purpose unknown · Manual review");
  const manualReviewCookie = rejected.getByText("session-cookie").closest("summary");
  expect(manualReviewCookie).toHaveTextContent("Possible purpose · Manual review");
  expect(rejected.queryByText("New since the measurement before the choice")).not.toBeInTheDocument();
  expect(rejected.queryByText(/cookie was observed here/)).not.toBeInTheDocument();
  expect(beforeCell.queryByText("New since the measurement before the choice")).not.toBeInTheDocument();
  fireEvent.click(manualReviewCookie);
  expect(rejected.getByText("The registry classifies this cookie as functional, but the scanner cannot determine whether it is necessary in this context.")).toBeVisible();
  expect(rejected.getByRole("link", { name: "Open Cookie Database" })).toBeVisible();
  const registryDetails = within(manualReviewCookie.parentElement);
  expect(registryDetails.queryByText("The registry suggests a purpose.")).not.toBeInTheDocument();
  expect(registryDetails.getByText("Registry category").nextElementSibling).toHaveTextContent("Functional");
  expect(registryDetails.getByText("Observed").nextElementSibling).toHaveTextContent("After the visitor said no");
  expect(rejected.queryByText("Rejected")).not.toBeInTheDocument();
  expect(rejected.queryByText("preferences")).not.toBeInTheDocument();

  const acceptedCount = within(table.getByRole("row", { name: /After Yes/ })).getByRole("button", { name: /Cookies that need review/ });
  fireEvent.click(acceptedCount);
  const accepted = within(tracking.getByRole("region", { name: "Cookies for selected measurement" }));
  const acceptedCookie = accepted.getByText("preferences").closest("summary");
  expect(acceptedCookie).toBeVisible();
  expect(acceptedCookie).toHaveTextContent("Likely used for analytics");
  const existingAcceptedCookie = accepted.getByText("session-cookie").closest("summary");
  expect(acceptedCookie.compareDocumentPosition(existingAcceptedCookie) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  expect(accepted.queryByText("New since the measurement before the choice")).not.toBeInTheDocument();
  expect(accepted.queryByText(/cookies were observed here/)).not.toBeInTheDocument();
  fireEvent.click(acceptedCount);
  expect(acceptedCookie).not.toBeVisible();

  fireEvent.click(tracking.getByText("Technical details"));
  const technical = within(technicalDetails);
  const measurements = within(technical.getByRole("table", { name: "Network measurements" }));
  expect(measurements.getByRole("row", { name: /After No/ })).toBeVisible();
  expect(measurements.getByRole("row", { name: /After Yes/ })).toBeVisible();
  expect(measurements.getAllByText("Completed")).toHaveLength(3);
  expect(technical.getByRole("table", { name: "Technical comparison" })).toBeVisible();
  expect(technical.queryByRole("table", { name: "Cookie comparison" })).not.toBeInTheDocument();
  expect(technical.queryByText("View additional cookie observations")).not.toBeInTheDocument();
  fireEvent.click(tracking.getByText("Show cookie comparison"));
  const cookieComparison = tracking.getByRole("table", { name: "Cookie comparison" });
  expect(cookieComparison).toBeVisible();
  expect(technicalDetails.contains(cookieComparison)).toBe(false);
  expect(tracking.queryByText("View additional cookie observations")).not.toBeInTheDocument();
  expect(tracking.getByRole("article", { name: "Only after Yes" })).toHaveTextContent("1 cookie was observed after Yes but not before the choice or after No.");
  fireEvent.click(tracking.getByText("View cookies (1)"));
  expect(tracking.getByRole("article", { name: "Only after Yes" })).toHaveTextContent("preferences");
  const infoButton = tracking.getByRole("button", { name: "About the measurement" });
  expect(infoButton).toBeVisible();
  expect(technicalDetails.querySelector("summary")).toContainElement(infoButton);
  expect(tracking.queryByRole("dialog")).not.toBeInTheDocument();
  expect(screen.getByText(/A request not being observed does not automatically mean/)).not.toBeVisible();
  expect(screen.getAllByText(/A request not being observed does not automatically mean/)).toHaveLength(1);
  expect(getConsentResult).toHaveBeenCalledExactlyOnceWith(scanId, expect.any(AbortSignal));
  expect(getRejectResult).toHaveBeenCalledExactlyOnceWith(scanId, expect.any(AbortSignal));
  expect(getAcceptResult).toHaveBeenCalledExactlyOnceWith(scanId, expect.any(AbortSignal));
  fireEvent.click(technical.getByRole("button", { name: "Show 4 requests before the choice" }));
  const requestDetails = within(technical.getByRole("region", { name: "Requests for selected measurement" }));
  const cdnRequests = requestDetails.getByText("cdn.example.com · 3 requests");
  expect(cdnRequests).toBeVisible();
  fireEvent.click(cdnRequests);
  fireEvent.click(requestDetails.getByText("View individual requests (3)"));
  expect(requestDetails.getByDisplayValue("https://cdn.example.com/script.js")).not.toBeVisible();
  const requestSummary = requestDetails.getByText("/script.js", { selector: "summary code" }).closest("summary");
  fireEvent.click(requestSummary);
  expect(requestDetails.getByDisplayValue("https://cdn.example.com/script.js")).not.toBeVisible();
  fireEvent.click(within(requestSummary.parentElement).getByText("Full URL"));
  expect(requestDetails.getByDisplayValue("https://cdn.example.com/script.js")).toBeVisible();
  expect(requestDetails.getAllByText("Consent state unknown")[0]).toBeVisible();
  expect(getCookieObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getNetworkObservations).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getConsentComparisonFindings).toHaveBeenCalledWith(scanId, expect.any(AbortSignal));
  expect(getThirdPartyServices).toHaveBeenCalledExactlyOnceWith(scanId, expect.any(AbortSignal));

  fireEvent.change(screen.getByRole("combobox", { name: "Language" }), { target: { value: "sv" } });
  expect(await screen.findByRole("heading", { name: "Cookies och externa tjänster" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Starta skanning" })).toBeVisible();
  expect(screen.getByRole("region", { name: "Externa anslutningar" })).toBe(externalCard);
  expect(screen.getByRole("region", { name: "Cookies", exact: true })).toBe(cookieCard);
  const svenskaMätningar = within(screen.getByRole("table", { name: "Nätverksmätningar" }));
  expect(svenskaMätningar.getByRole("columnheader", { name: "Externa domäner" })).toBeVisible();
  const föreValet = within(svenskaMätningar.getByRole("row", { name: /Före valet/ }));
  expect(föreValet.getAllByRole("cell").slice(0, 3).map(cell => cell.textContent.replace(/[▸▾]/g, ""))).toEqual(["4", "2", "2"]);
  expect(screen.getByRole("button", { name: "Visa 4 anrop före valet" })).toBeVisible();
  expect(screen.getByRole("table", { name: "Teknisk jämförelse" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Om mätningen" })).toBeVisible();
  expect(svenskaMätningar.getAllByText("Genomförd")).toHaveLength(3);
  expect(cdn.getByText("Informationen från anropet räcker inte för att avgöra vad det används till.")).toBeVisible();
  expect(external.getByRole("button", { name: "Visa Övriga externa domäner (2)" })).toHaveAttribute("aria-pressed", "true");
  expect(screen.getByRole("region", { name: "Cookiebanner" })).toBe(bannerRegion);
  expect(banner.getByRole("columnheader", { name: "Kontroll" })).toBeVisible();
  expect(banner.getByRole("columnheader", { name: "Status" })).toBeVisible();
  expect(within(banner.getByRole("row", { name: /Möjlighet att acceptera/ })).getByText("Hittades")).toBeVisible();
  expect(within(banner.getByRole("row", { name: /Möjlighet att ändra cookieinställningar/ })).getByText("Hittades inte")).toBeVisible();
  expect(screen.getByText("Skannern såg anrop till Vimeo bara efter ja i den här skanningen.")).toBeVisible();
  fireEvent.click(external.getByRole("button", { name: "Visa Granska först (1)" }));
  const svenskaAnalytics = within(external.getByText("www.google-analytics.com").closest("details"));
  fireEvent.click(svenskaAnalytics.getByText("www.google-analytics.com").closest("summary"));
  fireEvent.click(svenskaAnalytics.getByText("Visa enskilda anrop (3)"));
  for (const path of svenskaAnalytics.getAllByText("/g/collect", { selector: ".network-request summary code" })) {
    fireEvent.click(path.closest("summary"));
  }
  expect(svenskaAnalytics.getByText("Domänen och sökvägen matchar en adress som Google Analytics använder för att samla in data.")).toBeVisible();
  expect(svenskaAnalytics.getByText("Legacy explanation.")).toHaveAttribute("lang", "en");
  fireEvent.click(within(table.getByRole("row", { name: /Efter Nej/i })).getByRole("button", { name: /Cookies som behöver granskas/ }));
  const svenskaCookies = within(screen.getByRole("region", { name: "Cookies för vald mätning" }));
  expect(svenskaCookies.queryByText("Ny sedan mätningen före valet")).not.toBeInTheDocument();
  expect(svenskaCookies.queryByText(/cookie observerades här/)).not.toBeInTheDocument();
  expect(document.documentElement.lang).toBe("sv");
  expect(localStorage.getItem("gdpr-scanner-language")).toBe("sv");
  expect(startScan).toHaveBeenCalledTimes(1);

  fireEvent.change(screen.getByRole("combobox", { name: "Språk" }), { target: { value: "en" } });
  expect(await screen.findByRole("heading", { name: "Cookies and external services" })).toBeVisible();

});
