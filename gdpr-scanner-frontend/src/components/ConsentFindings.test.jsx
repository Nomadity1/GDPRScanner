import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getAcceptResult, getConsentComparisonFindings, getRejectResult } from "../api/scanApi";
import ConsentFindings from "./ConsentFindings";

vi.mock("../api/scanApi");
beforeEach(() => {
  vi.resetAllMocks();
  getRejectResult.mockResolvedValue({ reject: { status: "Completed", comparison: {} } });
  getAcceptResult.mockResolvedValue({ accept: { status: "Completed", comparison: { addedCookies: [] } } });
});

test("loads and displays consent findings for the scan", async () => {
  getConsentComparisonFindings.mockResolvedValue([
    {
      ruleId: "CONSENT-COOKIE-001",
      title: "Cookies remain after consent rejection",
      description: "Review these cookies.",
      type: "PotentialIssue",
      supportingObservationIds: ["cookie-1"],
    },
  ]);

  render(<ConsentFindings scanId="one" />);

  expect(screen.getByRole("status")).toHaveTextContent(
    "Loading consent findings...",
  );
  expect(
    await screen.findByText("Cookies remain after consent rejection"),
  ).toBeInTheDocument();
  expect(getConsentComparisonFindings).toHaveBeenCalledWith(
    "one",
    expect.any(AbortSignal),
  );
  expect(screen.getByText("cookie-1")).toBeInTheDocument();
});

test("shows the banner wording as evidence even without consent comparisons", async () => {
  const title = "The banner appears to treat continued use as consent";
  const matchedText = "Om du fortsätter att använda denna webbplats kommer vi att anta att du godkänner detta.";
  getRejectResult.mockResolvedValue({ reject: { status: "SettingsUnsupported" } });
  getAcceptResult.mockResolvedValue({ accept: { status: "ControlMissing" } });
  getConsentComparisonFindings.mockResolvedValue([{
    ruleId: "CONSENT-BANNER-001",
    title,
    description: "Review the banner wording.",
    type: "ManualReviewRequired",
    supportingObservationIds: ["banner-1"],
    evidence: [{ observationId: "banner-1", kind: "ConsentBanner", matchedText }],
  }]);

  render(<ConsentFindings scanId="one" />);

  expect(await screen.findByRole("heading", { name: title })).toBeVisible();
  expect(screen.getByText(matchedText)).toBeVisible();
  expect(screen.getByText("Manual review required")).toBeVisible();
  expect(screen.getByRole("link", { name: "PTS guidance on cookies" }))
    .toHaveAttribute("href", "https://pts.se/internet-och-telefoni/kakor-cookies/");
});

test("shows the empty message only after the API returns no findings", async () => {
  getConsentComparisonFindings.mockResolvedValue([]);

  render(<ConsentFindings scanId="one" />);

  expect(
    await screen.findByText("No consent-related findings were returned for the completed comparisons. This does not confirm that the website meets consent requirements."),
  ).toBeInTheDocument();
});

test("shows an API error rather than an empty result", async () => {
  getConsentComparisonFindings.mockRejectedValue(
    new Error("Could not load consent findings."),
  );

  render(<ConsentFindings scanId="one" />);

  expect(await screen.findByRole("alert")).toHaveTextContent(
    "Could not load consent findings.",
  );
  expect(
    screen.queryByText("No consent-related findings were returned for the completed comparisons. This does not confirm that the website meets consent requirements."),
  ).not.toBeInTheDocument();
});

test("aborts obsolete requests and ignores late responses", async () => {
  let resolveFirst;
  getConsentComparisonFindings
    .mockReturnValueOnce(new Promise((resolve) => { resolveFirst = resolve; }))
    .mockResolvedValueOnce([]);

  const { rerender } = render(<ConsentFindings scanId="one" />);
  const firstSignal = getConsentComparisonFindings.mock.calls[0][1];
  rerender(<ConsentFindings scanId="two" />);

  expect(firstSignal.aborted).toBe(true);
  expect(
    await screen.findByText("No consent-related findings were returned for the completed comparisons. This does not confirm that the website meets consent requirements."),
  ).toBeInTheDocument();
  await act(async () => resolveFirst([
    {
      ruleId: "CONSENT-COOKIE-001",
      title: "Stale finding",
      description: "Old scan.",
      type: "PotentialIssue",
      supportingObservationIds: [],
    },
  ]));
  expect(screen.queryByText("Stale finding")).not.toBeInTheDocument();
});

test("explains an unsupported Reject flow and preserves the observed Accept changes", async () => {
  getConsentComparisonFindings.mockResolvedValue([]);
  getRejectResult.mockResolvedValue({ reject: { status: "SettingsUnsupported" } });
  getAcceptResult.mockResolvedValue({ accept: {
    status: "Completed", comparison: { addedCookies: [{ id: "a" }, { id: "b" }] },
  } });
  render(<ConsentFindings scanId="slu" />);

  expect(await screen.findByText("Limited consent analysis")).toBeInTheDocument();
  expect(screen.getByText(/rejection step was not completed/)).toBeInTheDocument();
  expect(screen.getByText(/2 cookies were added after acceptance/)).toHaveTextContent("need manual review");
  expect(screen.queryByText(/No consent-related findings were returned for the completed/)).not.toBeInTheDocument();
});

test("shows incomplete coverage alongside actual findings", async () => {
  getConsentComparisonFindings.mockResolvedValue([{
    ruleId: "CONSENT-COOKIE-001", title: "Observed change", description: "Review the observation.",
    type: "Observed", supportingObservationIds: ["cookie-a"],
  }]);
  getAcceptResult.mockResolvedValue({ accept: { status: "InteractionFailed", comparison: { addedCookies: [{ id: "unusable" }] } } });
  render(<ConsentFindings scanId="partial" />);
  expect(await screen.findByText("Observed change")).toBeInTheDocument();
  expect(screen.getByText("Limited consent analysis")).toBeInTheDocument();
  expect(screen.getByText(/acceptance step was not completed/)).toBeInTheDocument();
  expect(screen.queryByText(/cookie was added/)).not.toBeInTheDocument();
});

test("a missing saved comparison does not imply zero changes", async () => {
  getConsentComparisonFindings.mockResolvedValue([]);
  getAcceptResult.mockResolvedValue({ accept: { status: "Completed", comparison: null } });
  render(<ConsentFindings scanId="missing-comparison" />);
  expect(await screen.findByText("Limited consent analysis")).toBeInTheDocument();
  expect(screen.getByText(/Accept measurement completed, but its comparison/)).toBeInTheDocument();
  expect(screen.queryByText(/cookies were added/)).not.toBeInTheDocument();
});

test("unavailable scenario data keeps findings and explains the unknown coverage", async () => {
  getConsentComparisonFindings.mockResolvedValue([]);
  getRejectResult.mockRejectedValue(new Error("Network unavailable"));
  render(<ConsentFindings scanId="network-error" />);
  expect(await screen.findByText(/Some scenario results could not be loaded/)).toBeInTheDocument();
  expect(screen.getByText("Limited consent analysis")).toBeInTheDocument();
});

test("a completed comparison with zero added cookies does not invent changes", async () => {
  getConsentComparisonFindings.mockResolvedValue([]);
  render(<ConsentFindings scanId="no-changes" />);
  expect(await screen.findByText(/No consent-related findings were returned for the completed/)).toBeInTheDocument();
  expect(screen.queryByText("Limited consent analysis")).not.toBeInTheDocument();
  expect(screen.queryByText(/cookies were added/)).not.toBeInTheDocument();
});

test("shows readable review statuses and the observations that support each finding", async () => {
  getConsentComparisonFindings.mockResolvedValue([
    {
      ruleId: "CONSENT-COOKIE-003",
      title: "Cookie without the Secure attribute",
      description: "Check whether Secure should be enabled.",
      type: "PotentialIssue",
      supportingObservationIds: ["cookie-1", "missing-1"],
      evidence: [{
        observationId: "cookie-1",
        kind: "Cookie",
        cookieName: "session",
        cookiePath: "/",
        domain: "example.com",
        secure: false,
        consentState: "BeforeConsent",
      }],
    },
    {
      ruleId: "CONSENT-REQUEST-004",
      title: "Third-party requests observed before consent",
      description: "Review what these requests are used for.",
      type: "ManualReviewRequired",
      supportingObservationIds: ["request-1"],
      evidence: [{
        observationId: "request-1",
        kind: "NetworkRequest",
        domain: "metrics.example.net",
        requestUrl: "https://metrics.example.net/collect",
        resourceType: "fetch",
        consentState: "BeforeConsent",
      }],
    },
  ]);

  render(<ConsentFindings scanId="one" />);

  expect(await screen.findByText("Manual review required")).toBeInTheDocument();
  expect(screen.getByText("Potential issue")).toBeInTheDocument();
  expect(screen.getByText(/GDPR compliance requires a separate assessment/)).toBeInTheDocument();

  const cookieDetails = screen.getByText("Supporting observations (2)").parentElement;
  expect(cookieDetails).not.toHaveAttribute("open");
  expect(cookieDetails).toHaveTextContent("Cookie session (example.com)");
  expect(cookieDetails).toHaveTextContent("Path /");
  expect(cookieDetails).toHaveTextContent("Secure attribute missing");
  expect(cookieDetails).toHaveTextContent("Before consent");
  expect(cookieDetails).toHaveTextContent("Observation details unavailable (reference missing-1)");
  expect(screen.queryByText("cookie-1")).not.toBeInTheDocument();

  const requestGroup = screen.getByText("Supporting observations (1)");
  fireEvent.click(requestGroup);
  const requestSummary = screen.getByText("metrics.example.net/collect").closest("summary");
  const requestUrl = screen.getByDisplayValue("https://metrics.example.net/collect");
  expect(requestUrl).not.toBeVisible();
  fireEvent.click(requestSummary);
  expect(requestUrl).not.toBeVisible();
  fireEvent.click(screen.getByText("Full URL"));
  expect(requestUrl).toBeVisible();
  expect(requestSummary.parentElement).toHaveTextContent("Before consent");
  expect(requestUrl.closest("a")).toBeNull();
});
