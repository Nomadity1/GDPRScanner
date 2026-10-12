import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getPrivacyPolicyResult } from "../api/scanApi";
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
