import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getAcceptResult, getConsentComparisonFindings, getRejectResult } from "../api/scanApi";
import ConsentFindings from "./ConsentFindings";
import { changeReportLanguage } from "../i18n";

vi.mock("../api/scanApi");
beforeEach(() => {
  vi.resetAllMocks();
  getRejectResult.mockResolvedValue({ reject: { status: "Completed", comparison: {} } });
  getAcceptResult.mockResolvedValue({ accept: { status: "Completed", comparison: { addedCookies: [] } } });
});

test("omits the separate only-Yes block when the comparison table has complete cookie evidence", async () => {
  getConsentComparisonFindings.mockResolvedValue([
    { ruleId: "CONSENT-COOKIE-002", title: "Cookies only after acceptance", description: "One cookie",
      type: "Observed", supportingObservationIds: ["yes"] },
  ]);
  render(<ConsentFindings scanId="in-table" partitionFindings scenarioResults={{
    baselineCookiesMeasured: true, baselineCookies: [],
    reject: { status: "Completed", cookies: [], comparison: {} },
    accept: { status: "Completed", cookies: [{ id: "yes", name: "only-yes", domain: "example.com", path: "/" }], comparison: {} },
  }}>{({ cookieFindings }) => cookieFindings}</ConsentFindings>);
  await waitFor(() => expect(getConsentComparisonFindings).toHaveBeenCalledTimes(1));
  await waitFor(() => expect(screen.queryByRole("status")).not.toBeInTheDocument());
  expect(screen.queryByRole("article", { name: "Only after Yes" })).not.toBeInTheDocument();
  expect(screen.queryByText("View cookies (1)")).not.toBeInTheDocument();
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
    await screen.findByText("Cookies observed before the choice and after No"),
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
  expect(await screen.findByText("Cookies observed before the choice and after No")).toBeInTheDocument();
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

const networkCountFindings = [
  { ruleId: "CONSENT-REQUEST-001", title: "Network requests remain after consent rejection",
    description: "Observed 63 network requests before and after Reject.", type: "PotentialIssue", supportingObservationIds: [] },
  { ruleId: "CONSENT-REQUEST-002", title: "Network requests observed only after consent acceptance",
    description: "Observed 41 network requests only after Accept.", type: "Observed", supportingObservationIds: [] },
  { ruleId: "CONSENT-REQUEST-003", title: "Network requests observed after Accept but not in the baseline",
    description: "Observed 41 network requests after Accept.", type: "Observed", supportingObservationIds: [] },
];

test("omits count-only network cards when their comparison groups are presented in the tables", async () => {
  getConsentComparisonFindings.mockResolvedValue(networkCountFindings);
  render(<ConsentFindings scanId="tables" partitionFindings scenarioResults={{
    reject: { status: "Completed", comparison: { remainingRequests: [] } },
    accept: { status: "Completed", comparison: { addedRequests: [] } },
  }}>{({ analysis }) => analysis}</ConsentFindings>);
  await waitFor(() => expect(screen.queryByRole("status")).not.toBeInTheDocument());
  expect(getConsentComparisonFindings).toHaveBeenCalledOnce();
  expect(screen.queryByText("View additional network observations")).not.toBeInTheDocument();
  expect(screen.queryByText("Requests still observed after No")).not.toBeInTheDocument();
  expect(screen.queryByText("New requests after Yes")).not.toBeInTheDocument();
  expect(screen.queryByText("Potential issue")).not.toBeInTheDocument();
});

test("preserves interpretations from other rules while hiding the repeated count cards", async () => {
  getConsentComparisonFindings.mockResolvedValue([...networkCountFindings, {
    ruleId: "CONSENT-REQUEST-099", title: "Review this specific destination",
    description: "This observation supplies additional context.", type: "ManualReviewRequired", supportingObservationIds: [],
  }]);
  render(<ConsentFindings scanId="interpretation" partitionFindings scenarioResults={{
    reject: { status: "Completed", comparison: { remainingRequests: [] } },
    accept: { status: "Completed", comparison: { addedRequests: [] } },
  }}>{({ analysis }) => analysis}</ConsentFindings>);
  const toggle = await screen.findByText("View additional network observations");
  fireEvent.click(toggle);
  expect(screen.getByText("Review this specific destination")).toBeVisible();
  expect(screen.queryByText("Requests still observed after No")).not.toBeInTheDocument();
  expect(screen.queryByText("New requests after Yes")).not.toBeInTheDocument();
});

test.each([
  ["missing comparison", { status: "Completed", comparison: null }],
  ["missing group", { status: "Completed", comparison: {} }],
  ["failed measurement", { status: "ObservationFailed", comparison: { remainingRequests: [] } }],
])("keeps a neutral interpretation when the table cannot represent the finding: %s", async (_, reject) => {
  getConsentComparisonFindings.mockResolvedValue([networkCountFindings[0], networkCountFindings[2]]);
  render(<ConsentFindings scanId="fallback" partitionFindings scenarioResults={{
    reject, accept: { status: "Completed", comparison: null },
  }}>{({ analysis }) => analysis}</ConsentFindings>);
  fireEvent.click(await screen.findByText("View additional network observations"));
  const noTitle = screen.getByText("Requests still observed after No");
  expect(noTitle).toBeVisible();
  expect(noTitle.closest("article")).toHaveAttribute("data-type", "ManualReviewRequired");
  expect(screen.getByText("Manual review required")).toBeVisible();
  const yesTitle = screen.getByText("New requests after Yes");
  expect(yesTitle).toBeVisible();
  expect(yesTitle.closest("article")).toHaveAttribute("data-type", "Observed");
  expect(screen.queryByText("Potential issue")).not.toBeInTheDocument();
  expect(screen.queryByText(/Observed 63|Observed 41/)).not.toBeInTheDocument();
});

test.each(["en", "sv"])("shows only-after-Yes cookies from saved observation IDs in %s without repeating baseline counts", async language => {
  await changeReportLanguage(language);
  getConsentComparisonFindings.mockResolvedValue([
    { ruleId: "CONSENT-COOKIE-001", title: "Repeated overlap count", description: "Observed 63 cookies.",
      type: "PotentialIssue", supportingObservationIds: ["retained"] },
    { ruleId: "CONSENT-COOKIE-000", title: "Repeated baseline count", description: "Observed 10 cookies.",
      type: "Observed", supportingObservationIds: ["baseline"] },
    { ruleId: "CONSENT-COOKIE-002", title: "Cookies only after acceptance", description: "Observed 999 cookies.",
      type: "Observed", supportingObservationIds: ["beta", "beta", "evidence-only"],
      evidence: [{ observationId: "evidence-only", kind: "Cookie", cookieName: "only-from-evidence", domain: "example.com" }] },
  ]);
  render(<ConsentFindings scanId="only-yes" partitionFindings scenarioResults={{
    baselineCookiesMeasured: true,
    reject: { status: "Completed", cookies: [], comparison: { remainingCookies: [] } },
    accept: { status: "Completed", comparison: { addedCookies: [{ id: "baseline" }] },
      cookies: [{ id: "alpha", name: "not-in-this-finding", domain: "example.com" },
        { id: "beta", name: "only-yes-cookie", domain: "example.com", consentState: "Accepted" }] },
  }}>{({ cookieFindings }) => cookieFindings}</ConsentFindings>);
  expect(await screen.findByRole("article", { name: language === "sv" ? "Endast efter ja" : "Only after Yes" })).toBeVisible();
  expect(screen.queryByText(language === "sv" ? "Visa ytterligare cookieobservationer" : "View additional cookie observations")).not.toBeInTheDocument();
  const note = screen.getByRole("article", { name: language === "sv" ? "Endast efter ja" : "Only after Yes" });
  expect(note).toHaveTextContent(language === "sv"
    ? "2 cookies observerades efter ja men inte före valet eller efter nej."
    : "2 cookies were observed after Yes but not before the choice or after No.");
  expect([...note.querySelectorAll("p strong.visitor-choice-word")].map(word => word.textContent))
    .toEqual(language === "sv" ? ["ja", "nej"] : ["Yes", "No"]);
  fireEvent.click(screen.getByText(language === "sv" ? "Visa cookies (2)" : "View cookies (2)"));
  expect(screen.getByText("only-yes-cookie")).toBeVisible();
  expect(screen.getByText(/only-from-evidence/)).toBeVisible();
  expect(screen.queryByText("not-in-this-finding")).not.toBeInTheDocument();
  expect(screen.queryByText(/Observed 999|Observed 63|Observed 10/)).not.toBeInTheDocument();
  expect(screen.queryByText("Repeated overlap count")).not.toBeInTheDocument();
  expect(screen.queryByText("Repeated baseline count")).not.toBeInTheDocument();
});

test.each([
  ["baseline unavailable", { baselineCookiesMeasured: false }],
  ["Reject incomplete", { reject: { status: "ControlMissing" } }],
  ["Accept incomplete", { accept: { status: "ObservationFailed" } }],
  ["Reject comparison unavailable", { reject: { status: "Completed", cookies: [], comparison: null } }],
  ["Accept cookies unavailable", { accept: { status: "Completed", cookies: null, comparison: {} } }],
])("does not claim cookies were seen only after Yes when %s, while keeping other relevant findings", async (_, overrides) => {
  getConsentComparisonFindings.mockResolvedValue([
    { ruleId: "CONSENT-COOKIE-002", title: "Only after acceptance", description: "One cookie after acceptance.",
      type: "Observed", supportingObservationIds: ["only"] },
    { ruleId: "CONSENT-COOKIE-003", title: "Check the Secure attribute",
      description: "Review whether Secure is needed for this cookie.", type: "PotentialIssue",
      supportingObservationIds: ["secure"], evidence: [
        { observationId: "secure", kind: "Cookie", cookieName: "contact-session", domain: "example.com", secure: false },
      ] },
  ]);
  render(<ConsentFindings scanId="incomplete-only-yes" partitionFindings scenarioResults={{
    baselineCookiesMeasured: true,
    reject: { status: "Completed", cookies: [], comparison: {} },
    accept: { status: "Completed", cookies: [{ id: "only", name: "only", domain: "example.com" }], comparison: {} },
    ...overrides,
  }}>{({ cookieFindings }) => cookieFindings}</ConsentFindings>);
  expect(await screen.findByRole("heading", { name: "Check the Secure attribute" })).toBeVisible();
  expect(screen.queryByText(/cookie was observed only after Yes/)).not.toBeInTheDocument();
  expect(screen.queryByText("View cookies (1)")).not.toBeInTheDocument();
  expect(screen.queryByText("View additional cookie observations")).not.toBeInTheDocument();
  fireEvent.click(screen.getByText("Supporting observations (1)"));
  expect(screen.getByText(/contact-session/)).toBeVisible();
});
