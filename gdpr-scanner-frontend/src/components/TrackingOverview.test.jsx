import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import * as api from "../api/scanApi";
import TrackingOverview from "./TrackingOverview";
import ExternalConnections from "./ExternalConnections";
import { changeReportLanguage } from "../i18n";

vi.mock("../api/scanApi");

test.each([
  ["BeforeConsent", true],
  ["Rejected", true],
  ["Accepted", false],
])("prioritizes analytics according to the scenario %s and shows saved policy evidence", (state, reviewFirst) => {
  const domain = "www.google-analytics.com";
  const serviceName = "Google Analytics";
  const requestsByState = {
    BeforeConsent: [], Rejected: [], Accepted: [],
    [state]: [{ id: "analytics", domain, partyType: "ThirdParty", assessment: { kind: "analytics", reviewFirst: true } }],
  };
  render(<ExternalConnections requestsByState={requestsByState} result={{
    observations: [{ domain, serviceName, consentState: state, requestCount: 1 }],
    policyReferences: [{ serviceName, status: "CategoryMentioned", excerpt: "We share data with analytics providers.",
      sourceUrl: "https://example.com/privacy" }],
  }} />);
  if (reviewFirst) fireEvent.click(screen.getByRole("button", { name: "Show Review first (1)" }));
  const review = screen.queryByRole("region", { name: "Review first" });
  if (reviewFirst) {
    expect(within(review).getByRole("heading", { name: serviceName })).toBeVisible();
    expect(screen.queryByRole("region", { name: "Other external domains" })).not.toBeInTheDocument();
  } else {
    expect(review).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Show Other external domains (1)" }));
    fireEvent.click(screen.getByText(domain).closest("summary"));
    expect(screen.getByText("The scanner saw requests to Google Analytics only after “Yes” in this scan.")).toBeVisible();
  }
  expect(screen.getByText("A relevant recipient category is mentioned")).toBeVisible();
  fireEvent.click(screen.getByText("View excerpt"));
  expect(screen.getByText("We share data with analytics providers.")).toBeVisible();
  expect(screen.getByRole("link", { name: "Open the reviewed privacy policy" })).toHaveAttribute("href", "https://example.com/privacy");
});

test("shows known purposes beside the domain and keeps other domains neutral", () => {
  const cookieConsent = {
    id: "consent-script",
    domain: "consent.cookiebot.com",
    partyType: "ThirdParty",
    assessment: { kind: "consentManagement", reasonCode: "cookiebotScript" },
  };
  const unknown = { id: "unknown", domain: "cdn.example.com", partyType: "ThirdParty" };
  render(<ExternalConnections requestsByState={{ BeforeConsent: [cookieConsent, unknown] }} result={{
    policyReferences: [{
      serviceName: "Cookiebot",
      status: "ServiceMentioned",
      excerpt: "We use Cookiebot to store your choices.",
    }],
  }} />);

  fireEvent.click(screen.getByRole("button", { name: "Show Other external domains (2)" }));
  const cookieSummary = screen.getByText(cookieConsent.domain).closest("summary");
  expect(within(cookieSummary).getByText("Cookiebot")).toBeVisible();
  expect(within(cookieSummary).getByText("Consent management")).toBeVisible();
  expect(within(screen.getByText(unknown.domain).closest("summary")).queryByText("Consent management")).not.toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Show Review first (0)" })).toHaveTextContent("0");
  fireEvent.click(cookieSummary);
  expect(screen.getByText("The service is mentioned in the privacy policy").closest("p"))
    .toHaveTextContent("Policy check: The service is mentioned in the privacy policy");
  expect(screen.getByText("We use Cookiebot to store your choices.")).not.toBeVisible();
  fireEvent.click(screen.getByText("View excerpt"));
  expect(screen.getByText("We use Cookiebot to store your choices.")).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Show Review first (0)" }));
  expect(cookieSummary).not.toBeInTheDocument();
  expect(screen.getByText("No services or domains were marked for priority review.")).toBeVisible();
});

test("distinguishes an empty no-choice measurement from missing or failed measurements", async () => {
  api.getCookieObservations.mockResolvedValue({ observations: [], beforeChoiceCookieSnapshotCount: 3 });
  api.getNetworkObservations.mockRejectedValue(new Error("Unavailable"));
  api.getRejectResult.mockResolvedValue({ reject: { status: "ControlMissing", cookies: [] } });
  api.getAcceptResult.mockRejectedValue(new Error("Unavailable"));
  api.getCookieInformation.mockResolvedValue({ cookieInformation: { detectionStatus: "NotDetected" } });
  const title = "The banner appears to treat continued use as consent";
  const matchedText = "Om du fortsätter att använda denna webbplats kommer vi att anta att du godkänner detta.";
  api.getConsentComparisonFindings.mockResolvedValue([
    {
      ruleId: "CONSENT-BANNER-001",
      title,
      description: "Review the banner wording.",
      type: "ManualReviewRequired",
      supportingObservationIds: ["banner-1"],
      evidence: [{ observationId: "banner-1", kind: "ConsentBanner", matchedText }],
    },
    {
      ruleId: "CONSENT-REQUEST-004",
      title: "Third-party requests observed before consent",
      description: "Review the network requests.",
      type: "ManualReviewRequired",
      supportingObservationIds: [],
    },
  ]);
  api.getConsentResult.mockResolvedValue({ consent: null });
  api.getThirdPartyServices.mockResolvedValue({ observations: null });

  render(<TrackingOverview scanId="partial" />);

  const table = within(await screen.findByRole("table", { name: "Cookie counts by visitor choice" }));
  const cookieHeading = within(screen.getByRole("region", { name: "Cookies", exact: true }))
    .getByRole("heading", { name: "Cookies", exact: true });
  expect(within(cookieHeading.closest("header")).getByRole("button", { name: "About cookies" })).toBeVisible();
  const noChoiceRow = within(table.getByRole("row", { name: /Before the choice/ }));
  fireEvent.click(noChoiceRow.getByText("About the cookie measurement"));
  expect(noChoiceRow.getByText("The scanner checked for cookies on page load and 2 more times while the page was left untouched.")).toBeVisible();
  expect(noChoiceRow.getAllByRole("cell")[0]).toHaveTextContent(/^0/);
  expect(noChoiceRow.queryByRole("list")).not.toBeInTheDocument();
  expect(table.getAllByText("Not measured")).toHaveLength(2);
  const rejectRow = within(table.getByRole("row", { name: /After No/ }));
  expect(rejectRow.getByText("The scanner could not find a usable way to reject cookies.")).toBeVisible();
  const acceptRow = within(table.getByRole("row", { name: /After Yes/ }));
  expect(acceptRow.getByText("The result for this step is unavailable.")).toBeVisible();
  expect(await screen.findByText("No link to cookie information was detected on the scanned page.")).toBeVisible();
  expect(await screen.findByText("External connections could not be checked.")).toBeVisible();

  const bannerRow = within(await screen.findByRole("row", { name: /Banner text suggests consent/ }));
  const disclosure = await bannerRow.findByText("Read the banner text");
  expect(bannerRow.getByText("Wording found")).toBeVisible();
  expect(bannerRow.getByText("Review the wording")).toBeVisible();
  expect(bannerRow.getByText(matchedText)).not.toBeVisible();
  fireEvent.click(disclosure);
  expect(bannerRow.getByText(matchedText)).toBeVisible();
  expect(screen.getAllByText(matchedText)).toHaveLength(1);
  const comparisons = screen.getByText("Technical details").closest("details");
  expect(comparisons).not.toHaveAttribute("open");
  expect(within(comparisons).getByText("Third-party requests observed before consent")).not.toBeVisible();
  expect(api.getConsentComparisonFindings).toHaveBeenCalledExactlyOnceWith("partial", expect.any(AbortSignal));
});

test.each([
  ["sv", "Antal cookies per besökarval", "Före valet", "Efter nej", "Efter ja", "Mätning saknas",
    "Skannern hittade ingen cookiebanner.", "Skannern hittade inget sätt att tacka nej som den kunde använda.",
    "Skannern hittade inget tydligt sätt att tacka ja."],
  ["en", "Cookie counts by visitor choice", "Before the choice", "After No", "After Yes", "Not measured",
    "The scanner did not find a cookie banner.", "The scanner could not find a usable way to reject cookies.",
    "The scanner could not find a clear way to accept cookies."],
])("shows observed cookies without a banner and leaves unavailable choices unmeasured in %s",
  async (language, tableName, beforeLabel, rejectLabel, acceptLabel, unmeasured, bannerMessage, rejectReason, acceptReason) => {
    await act(() => changeReportLanguage(language));
    api.getCookieObservations.mockResolvedValue({ beforeChoiceCookieSnapshotCount: 2, observations: [
      { id: "baseline", name: "no-banner-session", domain: "example.com", path: "/", consentState: "BeforeConsent" },
    ] });
    api.getNetworkObservations.mockResolvedValue({ observations: [] });
    api.getRejectResult.mockResolvedValue({ reject: { status: "ControlMissing", cookies: [] } });
    api.getAcceptResult.mockResolvedValue({ accept: { status: "ControlMissing", cookies: [] } });
    api.getCookieInformation.mockResolvedValue({ cookieInformation: { detectionStatus: "NotDetected" } });
    api.getConsentComparisonFindings.mockResolvedValue([]);
    api.getConsentResult.mockResolvedValue({ consent: { detectionStatus: "NotDetected" } });
    api.getThirdPartyServices.mockResolvedValue({ observations: [] });

    render(<TrackingOverview scanId="cookies-without-banner" />);

    expect(await screen.findByText(text => text.startsWith(bannerMessage))).toBeVisible();
    const table = within(await screen.findByRole("table", { name: tableName }));
    const before = within(table.getByRole("row", { name: new RegExp(beforeLabel) }));
    expect(before.getAllByRole("cell")[0]).toHaveTextContent(/^1$/);
    expect(before.queryByText(unmeasured)).not.toBeInTheDocument();
    fireEvent.click(before.getByText(language === "sv" ? "Om cookiemätningen" : "About the cookie measurement"));
    expect(before.getByText(language === "sv"
      ? "Skannern kontrollerade cookies vid sidladdning och en gång till medan sidan var orörd."
      : "The scanner checked for cookies on page load and once more while the page was left untouched.")).toBeVisible();
    for (const [label, reason] of [[rejectLabel, rejectReason], [acceptLabel, acceptReason]]) {
      const row = within(table.getByRole("row", { name: new RegExp(label, "i") }));
      expect(row.getAllByRole("cell")[0]).toHaveTextContent(/^–$/);
      expect(row.getByText(unmeasured)).toBeVisible();
      expect(row.getByText(reason)).toBeVisible();
      expect(row.queryByRole("button")).not.toBeInTheDocument();
    }
    fireEvent.click(before.getByRole("button"));
    expect(screen.getByText("no-banner-session")).toBeVisible();
  });

test("summarizes observed cookie purposes and keeps individual cookies expandable", async () => {
  api.getCookieObservations.mockResolvedValue({ beforeChoiceCookieSnapshotCount: 3, observations: [
    { id: "first", name: "_ga", domain: "example.com", consentState: "BeforeConsent",
      assessment: { purpose: "analytics", kind: "possibleIssue", label: "Possible issue" } },
    { id: "second", name: "unidentified", domain: "example.com", consentState: "BeforeConsent" },
  ] });
  api.getNetworkObservations.mockResolvedValue({ observations: [] });
  api.getRejectResult.mockResolvedValue({ reject: { status: "ControlMissing" } });
  api.getAcceptResult.mockResolvedValue({ accept: { status: "ControlMissing" } });
  api.getCookieInformation.mockResolvedValue({ cookieInformation: { detectionStatus: "NotDetected" } });
  api.getConsentComparisonFindings.mockResolvedValue([]);
  api.getConsentResult.mockResolvedValue({ consent: null });
  api.getThirdPartyServices.mockResolvedValue({ observations: [] });

  render(<TrackingOverview scanId="no-choice-cookies" />);

  const row = within(within(await screen.findByRole("table", { name: "Cookie counts by visitor choice" })).getByRole("row", { name: /Before the choice/ }));
  expect(row.getByRole("button", { name: /Cookies likely used for analytics/ })).toHaveTextContent("1");
  expect(row.getByRole("button", { name: /Cookies that need review/ })).toHaveTextContent("1");
  expect(screen.queryByText("_ga")).not.toBeInTheDocument();
  fireEvent.click(row.getByRole("button", { name: /Cookies likely used for analytics/ }));
  const list = within(screen.getByRole("region", { name: "Cookies for selected measurement" }));
  expect(list.getByText("_ga")).toBeVisible();
  expect(list.queryByText("unidentified")).not.toBeInTheDocument();
  fireEvent.click(row.getByRole("button", { name: /Cookies that need review/ }));
  expect(screen.getByText("unidentified")).toBeVisible();
  expect(screen.queryByText("_ga")).not.toBeInTheDocument();
});

test("describes known requests without assuming a result for a missing measurement", async () => {
  api.getCookieObservations.mockResolvedValue({ observations: [] });
  api.getNetworkObservations.mockResolvedValue({ observations: [] });
  api.getRejectResult.mockResolvedValue({ reject: { status: "ControlMissing" } });
  api.getAcceptResult.mockResolvedValue({ accept: {
    status: "Completed",
    cookies: [{ id: "accepted-cookie", name: "example-cookie", domain: "example.com" }],
    networkRequests: [{
      id: "vimeo-request", domain: "player.vimeo.com", resourceType: "fetch",
      requestUrl: "https://player.vimeo.com/video/123", consentState: "Accepted", partyType: "ThirdParty",
    }],
    comparison: null,
  } });
  api.getCookieInformation.mockResolvedValue({ cookieInformation: { detectionStatus: "NotDetected" } });
  api.getConsentComparisonFindings.mockResolvedValue([]);
  api.getConsentResult.mockResolvedValue({ consent: null });
  api.getThirdPartyServices.mockResolvedValue({ thirdPartyDomainCount: 2, knownServiceCount: 2, observations: [
    { id: "vimeo", domain: "player.vimeo.com", consentState: "Accepted", observationCount: 1,
      requestCount: 1, serviceName: "Vimeo", serviceCategory: "Video" },
    { id: "youtube-cookie", domain: "youtube.com", consentState: "Accepted", observationCount: 1,
      requestCount: 0, serviceName: "YouTube", serviceCategory: "Video" },
  ] });

  render(<TrackingOverview scanId="missing-reject" />);

  fireEvent.click(await screen.findByRole("button", { name: "Show Other external domains (2)" }));
  const otherExternal = within(screen.getByRole("region", { name: "Other external domains" }));
  const vimeoSummary = otherExternal.getByText("Vimeo").closest("summary");
  fireEvent.click(vimeoSummary);
  const vimeo = within(vimeoSummary.closest("details"));
  expect(vimeo.getByText("After Yes")).toBeVisible();
  expect(vimeo.queryByText(/only after “Yes”/)).not.toBeInTheDocument();
  expect(vimeo.queryByText("After No")).not.toBeInTheDocument();
  const youtube = within(otherExternal.getByText("YouTube").closest("summary"));
  expect(youtube.getByText("Seen through cookies")).toBeVisible();

  const acceptRow = within(within(screen.getByRole("table", { name: "Cookie counts by visitor choice" })).getByRole("row", { name: /After Yes/ }));
  fireEvent.click(acceptRow.getByRole("button", { name: /Cookies that need review/ }));
  expect(screen.getByText("example-cookie")).toBeVisible();
  expect(screen.queryByText("New since the measurement before the choice")).not.toBeInTheDocument();
});

test("explains missing accept and reject controls once", async () => {
  api.getCookieObservations.mockResolvedValue({ observations: [] });
  api.getNetworkObservations.mockResolvedValue({ observations: [] });
  api.getRejectResult.mockResolvedValue({ reject: { status: "SettingsUnsupported" } });
  api.getAcceptResult.mockResolvedValue({ accept: { status: "ControlMissing" } });
  api.getCookieInformation.mockResolvedValue({ cookieInformation: { detectionStatus: "NotDetected" } });
  api.getConsentComparisonFindings.mockResolvedValue([]);
  api.getConsentResult.mockResolvedValue({ consent: null });
  api.getThirdPartyServices.mockResolvedValue({ observations: [] });

  render(<TrackingOverview scanId="no-controls" />);

  const table = within(await screen.findByRole("table", { name: "Cookie counts by visitor choice" }));
  expect(table.getAllByRole("rowheader")).toHaveLength(3);
  const afterNo = within(table.getByRole("row", { name: /After No/ }));
  const afterYes = within(table.getByRole("row", { name: /After Yes/ }));
  expect(afterNo.getByText("Not measured")).toBeVisible();
  expect(afterYes.getByText("Not measured")).toBeVisible();
  expect(afterNo.getByText("The scanner could not find a usable way to reject cookies.")).toBeVisible();
  expect(afterYes.getByText("The scanner could not find a clear way to accept cookies.")).toBeVisible();
  expect(await screen.findByText("No link to cookie information was detected on the scanned page.")).toBeVisible();
});
