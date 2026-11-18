import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getPrivacyPolicyResult } from "../api/scanApi";
import { changeReportLanguage } from "../i18n";
import PrivacyPolicyResultLoader from "./PrivacyPolicyResultLoader";

// Replace API requests with controlled responses.
vi.mock("../api/scanApi");

beforeEach(() => {
  vi.resetAllMocks();
});

test("shows loading followed by the privacy-policy result", async () => {
  const scanId = "11111111-1111-1111-1111-111111111111";
  let resolveResult;

  // Keep the request pending so we can check the loading message.
  getPrivacyPolicyResult.mockReturnValue(
    new Promise((resolve) => {
      resolveResult = resolve;
    }),
  );

  render(<PrivacyPolicyResultLoader scanId={scanId} />);

  expect(screen.getByRole("status")).toHaveTextContent(
    "Loading privacy-policy result...",
  );

  // Simulate the API returning a detected policy.
  await act(async () => {
    resolveResult({
      scanId,
      status: "Completed",
      policy: {
        detectionStatus: "Found",
        policyUrl: "https://example.com/privacy",
        retrievalStatus: "Succeeded",
      },
    });
  });

  expect(
    await screen.findByText("A privacy-policy link was found."),
  ).toBeInTheDocument();

  expect(
    screen.queryByText("Loading privacy-policy result..."),
  ).not.toBeInTheDocument();

  expect(getPrivacyPolicyResult).toHaveBeenCalledWith(
    scanId,
    expect.any(AbortSignal),
  );
});

test("shows an error when loading the result fails", async () => {
  // Simulate a failed API request.
  getPrivacyPolicyResult.mockRejectedValue(
    new Error("Could not load the privacy-policy result."),
  );

  render(
    <PrivacyPolicyResultLoader scanId="11111111-1111-1111-1111-111111111111" />,
  );

  expect(await screen.findByRole("alert")).toHaveTextContent(
    "Could not load the privacy-policy result.",
  );

  expect(
    screen.queryByText("Loading privacy-policy result..."),
  ).not.toBeInTheDocument();

  expect(
    screen.queryByRole("region", { name: "Privacy policy result" }),
  ).not.toBeInTheDocument();
});

test("localizes the policy report and hides the duplicate link finding", async () => {
  const policyUrl = "https://example.com/privacy";
  const excerpt = "You can ask for a copy of your personal data.";
  getPrivacyPolicyResult.mockResolvedValue({
    scannedUrl: "https://example.com/",
    policy: {
      detectionStatus: "Found",
      retrievalStatus: "Succeeded",
      policyUrl,
      analysis: [
        { category: "DataSubjectRights", status: "Found", evidenceText: excerpt },
        { category: "InternationalTransfers", status: "NotFound" },
      ],
    },
    findings: [{
      id: "policy-found",
      ruleId: "PRIVACY_POLICY_FOUND",
      type: "Observed",
      title: "Privacy policy link detected",
      description: "A potential privacy policy link was detected.",
      evidence: [{ observationId: "policy", text: "Privacy notice", sourceUrl: "https://example.com/" }],
    }],
  });

  render(<PrivacyPolicyResultLoader scanId="completed-scan" />);
  expect(await screen.findByRole("table", { name: "Policy analysis" })).toBeVisible();
  fireEvent.click(screen.getAllByText("View details")[0]);
  const evidenceLink = screen.getByRole("link", { name: "Open evidence ↗" });
  const evidenceHref = evidenceLink.getAttribute("href");

  await act(async () => changeReportLanguage("sv"));

  expect(screen.getByRole("heading", { name: "Skanningsresultat" })).toBeVisible();
  expect(screen.getByRole("region", { name: "Integritetspolicy" })).toBeVisible();
  expect(screen.getAllByRole("heading", { name: "Integritetspolicy", exact: true })).toHaveLength(1);
  expect(screen.getByRole("link", { name: "Öppna integritetspolicyn" })).toHaveAttribute("href", policyUrl);
  expect(screen.getByRole("table", { name: "Analys av integritetspolicyn" })).toBeVisible();
  expect(screen.getAllByRole("columnheader").map(header => header.textContent))
    .toEqual(["Kontroll", "Status", "Detaljer"]);
  const rightsRow = screen.getByRole("rowheader", { name: "Registrerades rättigheter" }).closest("tr");
  const [, detailsCell] = within(rightsRow).getAllByRole("cell");
  const toggle = within(detailsCell).getByRole("button", { name: "Dölj detaljer" });
  expect(toggle).toHaveAttribute("aria-expanded", "true");
  expect(screen.getByText("Behöver bedömas")).toHaveAttribute("data-status", "ManualReviewRequired");
  expect(screen.queryByRole("heading", { name: "Fynd" })).not.toBeInTheDocument();
  expect(screen.queryByText("Privacy notice")).not.toBeInTheDocument();
  expect(screen.getByText(excerpt)).toBeVisible();
  expect(screen.getByRole("link", { name: "Öppna textutdraget på källsidan ↗" })).toHaveAttribute("href", evidenceHref);
  fireEvent.click(toggle);
  expect(toggle).toHaveAttribute("aria-expanded", "false");
  expect(screen.getByText(excerpt)).not.toBeVisible();
  expect(getPrivacyPolicyResult).toHaveBeenCalledTimes(1);
});

test("aborts the request when the component unmounts", () => {
  // Keep the request pending while the component is mounted.
  getPrivacyPolicyResult.mockImplementation(() => new Promise(() => {}));

  const { unmount } = render(
    <PrivacyPolicyResultLoader scanId="11111111-1111-1111-1111-111111111111" />,
  );

  // Capture the cancellation signal passed to the API function.
  const signal = getPrivacyPolicyResult.mock.calls[0][1];

  expect(signal.aborted).toBe(false);

  // Removing the component should cancel its pending request.
  unmount();

  expect(signal.aborted).toBe(true);
});

test("ignores an old response after the scan ID changes", async () => {
  let resolveFirstRequest;

  // Keep the first scan's request pending.
  getPrivacyPolicyResult.mockImplementationOnce(
    () =>
      new Promise((resolve) => {
        resolveFirstRequest = resolve;
      }),
  );

  // Return the second scan's result immediately.
  getPrivacyPolicyResult.mockResolvedValueOnce({
    policy: {
      detectionStatus: "NotDetected",
      retrievalStatus: "NotAttempted",
    },
  });

  const { rerender } = render(
    <PrivacyPolicyResultLoader scanId="first-scan" />,
  );

  const firstSignal = getPrivacyPolicyResult.mock.calls[0][1];

  // Switch to another scan before the first request finishes.
  rerender(<PrivacyPolicyResultLoader scanId="second-scan" />);

  expect(firstSignal.aborted).toBe(true);

  expect(
    await screen.findByText(
      "No privacy-policy link was detected on the scanned page.",
    ),
  ).toBeInTheDocument();

  // Simulate an old response arriving despite cancellation.
  await act(async () => {
    resolveFirstRequest({
      policy: {
        detectionStatus: "Found",
        policyUrl: "https://example.com/old-policy",
        retrievalStatus: "Succeeded",
      },
    });
  });

  // The second scan's result must remain visible.
  expect(
    screen.getByText(
      "No privacy-policy link was detected on the scanned page.",
    ),
  ).toBeInTheDocument();

  expect(
    screen.queryByRole("link", { name: "Open privacy policy" }),
  ).not.toBeInTheDocument();
});

test("shows scanned URL, policy and findings with evidence", async () => {
  getPrivacyPolicyResult.mockResolvedValueOnce({
    scanId: "completed-scan",
    scannedUrl: "https://example.com/start",
    status: "Completed",
    policy: {
      detectionStatus: "Found",
      policyUrl: "https://example.com/privacy",
      retrievalStatus: "Succeeded",
    },
    findings: [
      {
        id: "finding-1",
        type: "ManualReviewRequired",
        title: "Review the policy information",
        description: "The detected information needs manual assessment.",
        evidence: [
          {
            observationId: "observation-1",
            sourceUrl: "https://example.com/source",
            text: "Integritetspolicy",
          },
        ],
      },
    ],
  });

  render(<PrivacyPolicyResultLoader scanId="completed-scan" />);

  // Verify scan metadata from the fetched result.
  const scannedUrlLabel = await screen.findByText("Scanned URL:");

  expect(scannedUrlLabel.closest("p")).toHaveTextContent(
    "Scanned URL: https://example.com/start",
  );

  // Verify the policy and findings are both displayed.
  expect(
    screen.getByRole("link", { name: "Open privacy policy" }),
  ).toHaveAttribute("href", "https://example.com/privacy");

  expect(
    screen.getByRole("heading", { name: "Manual review required" }),
  ).toBeInTheDocument();

  expect(screen.getByText("Review the policy information")).toBeInTheDocument();

  expect(
    screen.getByText("The detected information needs manual assessment."),
  ).toBeInTheDocument();

  // Verify supporting evidence reaches the findings component.
  expect(screen.getByText("Integritetspolicy")).toBeInTheDocument();

  expect(
    screen.getByRole("link", { name: "https://example.com/source" }),
  ).toHaveAttribute("href", "https://example.com/source");

  expect(getPrivacyPolicyResult).toHaveBeenCalledWith(
    "completed-scan",
    expect.any(AbortSignal),
  );
});
