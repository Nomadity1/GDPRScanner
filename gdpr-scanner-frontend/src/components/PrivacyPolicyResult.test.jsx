import { fireEvent, render, screen } from "@testing-library/react";
import { expect, test } from "vitest";
import PrivacyPolicyResult from "./PrivacyPolicyResult";

// Verify that each detection outcome is explained to the user.
test.each([
  ["Found", "A privacy-policy link was found."],
  ["NotDetected", "No privacy-policy link was detected on the scanned page."],
  ["CouldNotCheck", "The page could not be checked for a privacy-policy link."],
])("displays the %s detection outcome", (detectionStatus, message) => {
  render(<PrivacyPolicyResult policy={{ detectionStatus }} />);

  expect(screen.getByText(message)).toBeInTheDocument();
});

// An unavailable result must not be presented as a completed search.
test("shows that the result is unavailable when policy is null", () => {
  render(<PrivacyPolicyResult policy={null} />);

  expect(
    screen.getByText("Privacy-policy result is not available yet."),
  ).toBeInTheDocument();

  expect(
    screen.queryByText(
      "No privacy-policy link was detected on the scanned page.",
    ),
  ).not.toBeInTheDocument();
});

test("displays the detected policy URL as a link", () => {
  render(
    <PrivacyPolicyResult
      policy={{
        detectionStatus: "Found",
        policyUrl: "https://example.com/privacy",
      }}
    />,
  );

  const link = screen.getByRole("link", {
    name: "Open privacy policy",
  });

  expect(link).toHaveAttribute("href", "https://example.com/privacy");
  expect(link).toHaveAttribute("target", "_blank");
  expect(link).toHaveAttribute("rel", "noopener noreferrer");
});

test.each([null, "", "javascript:alert(1)", "ftp://example.com/privacy"])(
  "does not render a link for an unsupported URL: %s",
  (policyUrl) => {
    render(
      <PrivacyPolicyResult
        policy={{
          detectionStatus: "Found",
          policyUrl,
        }}
      />,
    );

    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  },
);

test("shows the retrieval error and keeps the policy link visible", () => {
  render(
    <PrivacyPolicyResult
      policy={{
        detectionStatus: "Found",
        retrievalStatus: "Failed",
        policyUrl: "https://example.com/privacy",
        errorMessage: "The privacy-policy page took too long to load.",
      }}
    />,
  );

  // Explain the failure without hiding the detected policy link.
  expect(screen.getByRole("alert")).toHaveTextContent(
    "The privacy-policy page took too long to load.",
  );

  expect(
    screen.getByRole("link", { name: "Open privacy policy" }),
  ).toHaveAttribute("href", "https://example.com/privacy");
});

test.each([null, "", "   "])(
  "shows a fallback when the retrieval error is empty: %s",
  (errorMessage) => {
    render(
      <PrivacyPolicyResult
        policy={{
          detectionStatus: "Found",
          retrievalStatus: "Failed",
          policyUrl: "https://example.com/privacy",
          errorMessage,
        }}
      />,
    );

    expect(screen.getByRole("alert")).toHaveTextContent(
      "The privacy-policy link was found, but its content could not be retrieved.",
    );
  },
);

test("explains that detecting a policy does not confirm legal sufficiency", () => {
  render(
    <PrivacyPolicyResult
      policy={{
        detectionStatus: "Found",
        retrievalStatus: "Succeeded",
        policyUrl: "https://example.com/privacy",
      }}
    />,
  );

  expect(
    screen.getByText(
      /Finding a privacy policy does not confirm that its content is legally sufficient/,
    ),
  ).toBeInTheDocument();
});


function renderEvidence(evidenceText, finalUrl = "https://example.com/privacy") {
  render(<PrivacyPolicyResult policy={{
    detectionStatus: "Found",
    policyUrl: "https://example.com/old-policy",
    finalUrl,
    analysis: [{ category: "DataSubjectRights", status: "Found", evidenceText }],
  }} />);
  const excerpt = screen.getByText(evidenceText.replace(/\s+/g, " "));
  expect(excerpt).not.toBeVisible();
  fireEvent.click(screen.getByText("View details"));
  expect(excerpt).toBeVisible();
}

test("evidence links target a single list item instead of crossing an introduction and list block", () => {
  const evidence = "rätt att:\n\n• få veta vilka personuppgifter vi behandlar om dig";
  renderEvidence(evidence);

  const link = screen.getByRole("link", { name: "Open evidence ↗" });
  expect(link).toHaveAttribute("href", `https://example.com/privacy#:~:text=${encodeURIComponent("få veta vilka personuppgifter vi behandlar")}`);
  expect(link).toHaveAttribute("target", "_blank");
  expect(link).toHaveAttribute("rel", "noopener noreferrer");
  expect(screen.getByText(/rätt att:/).tagName).toBe("BLOCKQUOTE");
});

test("English evidence links skip list introductions too", () => {
  renderEvidence("right to:\n- Access the personal data we process about them");
  expect(screen.getByRole("link", { name: "Open evidence ↗" })).toHaveAttribute("href",
    `https://example.com/privacy#:~:text=${encodeURIComponent("Access the personal data we process")}`);
});

test("evidence links replace old anchors and encode text-fragment punctuation", () => {
  renderEvidence("receive machine-readable personal data, when requested", "https://example.com/privacy#old-anchor");
  const phrase = "receive machine-readable personal data, when requested";
  expect(screen.getByRole("link", { name: "Open evidence ↗" })).toHaveAttribute("href",
    `https://example.com/privacy#:~:text=${encodeURIComponent(phrase).replace(/-/g, "%2D")}`);
});

test("evidence links normalize nonbreaking spaces within one line", () => {
  renderEvidence("Access\u00a0the\u00a0personal\u00a0data we process about you");
  expect(screen.getByRole("link", { name: "Open evidence ↗" })).toHaveAttribute("href",
    `https://example.com/privacy#:~:text=${encodeURIComponent("Access the personal data we process")}`);
});

test.each(["javascript:alert(1)", "https://", "not a URL"])(
  "keeps evidence visible without a source link for an invalid final URL: %s", (url) => {
    renderEvidence("Access the personal data we process", url);
    expect(screen.queryByRole("link", { name: "Open evidence ↗" })).not.toBeInTheDocument();
    expect(screen.getByText("Access the personal data we process").tagName).toBe("BLOCKQUOTE");
    expect(screen.getByText(/Highlighting on the source page/)).toBeInTheDocument();
  },
);


test("evidence stays readable without yellow mark elements", () => {
  const { container } = render(<PrivacyPolicyResult policy={{
    detectionStatus: "Found", policyUrl: "https://example.com/privacy",
    analysis: [{ category: "ContactOrDataProtectionOfficer", status: "Found",
      evidenceText: "For privacy questions, contact us at privacy@example.com." }],
  }} />);
  fireEvent.click(screen.getByText("View details"));
  expect(container.querySelector("mark")).not.toBeInTheDocument();
  expect(screen.getByText("For privacy questions, contact us at privacy@example.com.")).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Open evidence ↗" })).toHaveAttribute("href",
    `https://example.com/privacy#:~:text=${encodeURIComponent("For privacy questions, contact us at")}`);
});


test.each(["ManualReviewRequired", "NotFound"])(
  "transfer status %s is shown as a neutral applicability assessment", (status) => {
    render(<PrivacyPolicyResult policy={{ detectionStatus: "Found", analysis: [
      { category: "InternationalTransfers", status },
    ] }} />);
    expect(screen.getByRole("rowheader", { name: /Transfers outside the EU\/EEA/ })).toBeInTheDocument();
    expect(screen.getByText("Needs assessment")).toHaveAttribute("data-status", "ManualReviewRequired");
    expect(screen.queryByText("Not found")).not.toBeInTheDocument();
    fireEvent.click(screen.getByText("View details"));
    expect(screen.getByText(/This is not necessarily a deficiency/)).toBeInTheDocument();
    expect(screen.getByText(/Check whether your organisation transfers personal data/)).toBeInTheDocument();
  },
);

test("a policy stating no transfers is information, not a not-applicable or legal approval result", () => {
  render(<PrivacyPolicyResult policy={{ detectionStatus: "Found", policyUrl: "https://example.com/privacy", analysis: [
    { category: "InternationalTransfers", status: "Found", evidenceText: "We do not transfer personal data outside the EEA." },
  ] }} />);
  expect(screen.getByText("Information identified")).toBeInTheDocument();
  fireEvent.click(screen.getByText("View details"));
  expect(screen.getByText("We do not transfer personal data outside the EEA.")).toBeInTheDocument();
  expect(screen.getByText(/This may also state that no transfers take place/)).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Open evidence ↗" })).toBeInTheDocument();
  expect(screen.queryByText("Not applicable")).not.toBeInTheDocument();
});

test("other categories retain their Not found presentation", () => {
  render(<PrivacyPolicyResult policy={{ detectionStatus: "Found", analysis: [
    { category: "LegalBases", status: "NotFound" },
  ] }} />);
  expect(screen.getByText("Not found")).toHaveAttribute("data-status", "NotFound");
  expect(screen.queryByText("View details")).not.toBeInTheDocument();
  expect(screen.queryByText("Needs assessment")).not.toBeInTheDocument();
});
